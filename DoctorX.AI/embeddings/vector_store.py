import json
import math
import os
import re
import sqlite3
from collections import Counter
from dataclasses import dataclass
from typing import Dict, List, Optional, Sequence


@dataclass
class RetrievedChunk:
    document_version_id: str
    title: str
    institution: str
    published_date: str
    source_tier: int
    section_heading: str
    chunk_text: str
    language_code: str
    score: float


def _tokenize(text: str) -> List[str]:
    return re.findall(r"[\w\u1200-\u137F]+", text.lower())


def compute_sparse_embedding(text: str) -> Dict[str, float]:
    tokens = _tokenize(text)
    if not tokens:
        return {}
    counts = Counter(tokens)
    norm = math.sqrt(sum(v * v for v in counts.values())) or 1.0
    return {k: v / norm for k, v in counts.items()}


def cosine_similarity(a: Dict[str, float], b: Dict[str, float]) -> float:
    if not a or not b:
        return 0.0
    common = set(a.keys()) & set(b.keys())
    return sum(a[k] * b[k] for k in common)


class VectorStore:
    """
    Stores chunk embeddings in local SQLite (for zero-config local & test execution)
    and mirrors the pgvector-compatible schema & approved-only filtering contract.
    """

    def __init__(self, db_path: str):
        self.db_path = db_path
        os.makedirs(os.path.dirname(db_path) or ".", exist_ok=True)
        self._init_db()

    def _init_db(self) -> None:
        with sqlite3.connect(self.db_path) as conn:
            conn.execute(
                """
                CREATE TABLE IF NOT EXISTS document_vectors (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    document_version_id TEXT NOT NULL,
                    chunk_index INTEGER NOT NULL,
                    title TEXT NOT NULL,
                    institution TEXT NOT NULL,
                    published_date TEXT NOT NULL,
                    source_tier INTEGER NOT NULL,
                    section_heading TEXT NOT NULL,
                    chunk_text TEXT NOT NULL,
                    language_code TEXT NOT NULL,
                    embedding_json TEXT NOT NULL,
                    UNIQUE(document_version_id, chunk_index)
                )
                """
            )

    def upsert_chunks(
        self,
        document_version_id: str,
        title: str,
        institution: str,
        published_date: Optional[str],
        source_tier: int,
        chunks: Sequence[dict],
    ) -> None:
        pub = published_date or "Unspecified"
        with sqlite3.connect(self.db_path) as conn:
            conn.execute("DELETE FROM document_vectors WHERE document_version_id = ?", (document_version_id,))
            for ch in chunks:
                emb = compute_sparse_embedding(f"{title} {ch['section_heading']} {ch['chunk_text']}")
                conn.execute(
                    """
                    INSERT INTO document_vectors (
                        document_version_id, chunk_index, title, institution,
                        published_date, source_tier, section_heading, chunk_text,
                        language_code, embedding_json
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """,
                    (
                        document_version_id,
                        ch["chunk_index"],
                        title,
                        institution,
                        pub,
                        source_tier,
                        ch["section_heading"],
                        ch["chunk_text"],
                        ch["language_code"],
                        json.dumps(emb),
                    ),
                )

    def search_approved(
        self,
        query: str,
        approved_version_ids: Sequence[str],
        top_k: int = 5,
    ) -> List[RetrievedChunk]:
        if not approved_version_ids:
            return []

        query_emb = compute_sparse_embedding(query)
        if not query_emb:
            return []

        placeholders = ",".join("?" for _ in approved_version_ids)
        sql = f"""
            SELECT document_version_id, title, institution, published_date,
                   source_tier, section_heading, chunk_text, language_code, embedding_json
            FROM document_vectors
            WHERE document_version_id IN ({placeholders})
        """
        results: List[RetrievedChunk] = []
        with sqlite3.connect(self.db_path) as conn:
            for row in conn.execute(sql, list(approved_version_ids)):
                emb = json.loads(row[8])
                sim = cosine_similarity(query_emb, emb)
                if sim > 0.05:
                    results.append(RetrievedChunk(
                        document_version_id=row[0],
                        title=row[1],
                        institution=row[2],
                        published_date=row[3],
                        source_tier=row[4],
                        section_heading=row[5],
                        chunk_text=row[6],
                        language_code=row[7],
                        score=sim,
                    ))

        # Sort by clinical source priority tier (lower tier = higher authority) + semantic relevance
        results.sort(key=lambda r: (r.source_tier, -r.score))
        return results[:top_k]
