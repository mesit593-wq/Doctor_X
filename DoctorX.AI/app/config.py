import os
from dataclasses import dataclass


@dataclass(frozen=True)
class Settings:
    internal_token: str = os.getenv("AI_SERVICE_INTERNAL_TOKEN", "")
    llm_provider: str = os.getenv("LLM_PROVIDER", "gemini").lower()
    llm_api_key: str = os.getenv("LLM_API_KEY", "")
    llm_model_name: str = os.getenv("LLM_MODEL_NAME", "gemini-2.5-flash")
    vector_db_conn: str = os.getenv("VECTOR_DB_CONNECTION_STRING", "")
    local_vector_db_path: str = os.getenv("LOCAL_VECTOR_DB_PATH", "storage/vectors.db")

    @property
    def llm_configured(self) -> bool:
        return bool(self.llm_api_key) and not self.llm_api_key.startswith("REPLACE_")

    @property
    def pgvector_configured(self) -> bool:
        return bool(self.vector_db_conn) and "CHANGE_ME" not in self.vector_db_conn


settings = Settings()
