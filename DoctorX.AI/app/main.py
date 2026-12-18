from fastapi import FastAPI
from routers.internal import router as internal_router

app = FastAPI(
    title="DOCTOR X AI & RAG Service",
    description="Medical document ingestion, multilingual retrieval, source verification, and clinical safety checks.",
    version="1.0.0",
)

app.include_router(internal_router)
