
from pathlib import Path

import chromadb
import ollama


EMBEDDING_MODEL = "nomic-embed-text"
COLLECTION_NAME = "tradetrace_knowledge"
DATABASE_PATH = "data/chroma"


def get_collection():
    """
    Create or connect to the persistent ChromaDB collection.
    """
    Path(DATABASE_PATH).mkdir(parents=True, exist_ok=True)

    client = chromadb.PersistentClient(path=DATABASE_PATH)

    collection = client.get_or_create_collection(
        name=COLLECTION_NAME,
        metadata={"hnsw:space": "cosine"}
    )

    return collection


def generate_embedding(text: str) -> list[float]:
    """
    Generate an embedding using the local Ollama model.
    """
    response = ollama.embed(
        model=EMBEDDING_MODEL,
        input=text
    )

    return response["embeddings"][0]


def add_chunks(collection, chunks: list[dict]):
    """
    Generate embeddings and store knowledge-base chunks.
    """
    if not chunks:
        return

    ids = []
    documents = []
    metadatas = []
    embeddings = []

    for chunk in chunks:
        chunk_id = f"{chunk['source']}:{chunk['chunk_id']}"

        ids.append(chunk_id)
        documents.append(chunk["content"])

        metadatas.append({
            "title": chunk["title"],
            "source": chunk["source"],
            "category": chunk["category"],
            "chunk_id": chunk["chunk_id"]
        })

        embeddings.append(
            generate_embedding(chunk["content"])
        )

    collection.upsert(
        ids=ids,
        documents=documents,
        metadatas=metadatas,
        embeddings=embeddings
    )


def replace_source_chunks(collection, chunks: list[dict]):
    """
    Replace all indexed chunks belonging to one source file.

    Generate embeddings before modifying the collection.
    Remove obsolete chunks after successfully upserting new chunks.
    """

    if not chunks:
        return

    source_name = chunks[0]["source"]

    # Ensure all chunks belong to the same source.
    if any(chunk["source"] != source_name for chunk in chunks):
        raise ValueError("All chunks must belong to the same source.")

    ids = []
    documents = []
    metadatas = []
    embeddings = []

    # Generate all embeddings before changing ChromaDB.
    for chunk in chunks:
        chunk_id = f"{source_name}:{chunk['chunk_id']}"

        ids.append(chunk_id)
        documents.append(chunk["content"])

        metadatas.append({
            "title": chunk["title"],
            "source": chunk["source"],
            "category": chunk["category"],
            "chunk_id": chunk["chunk_id"]
        })

        embeddings.append(
            generate_embedding(chunk["content"])
        )

    # Insert new content or update existing IDs.
    collection.upsert(
        ids=ids,
        documents=documents,
        metadatas=metadatas,
        embeddings=embeddings
    )

    # Find old records belonging to this source.
    existing = collection.get(
        where={"source": source_name},
        include=["metadatas"]
    )

    new_ids = set(ids)

    stale_ids = [
        existing_id
        for existing_id in existing["ids"]
        if existing_id not in new_ids
    ]

    # Remove obsolete chunks.
    if stale_ids:
        collection.delete(ids=stale_ids)


def search_chunks(
    collection,
    query: str,
    n_results: int = 3,
    max_distance: float = 0.30
) -> dict:
    """
    Retrieve only chunks within the cosine distance threshold.
    """

    query_embedding = generate_embedding(query)

    results = collection.query(
        query_embeddings=[query_embedding],
        n_results=n_results,
        include=["documents", "metadatas", "distances"]
    )

    filtered = [
        (document, metadata, distance)
        for document, metadata, distance in zip(
            results["documents"][0],
            results["metadatas"][0],
            results["distances"][0]
        )
        if distance <= max_distance
    ]

    return {
        "documents": [[item[0] for item in filtered]],
        "metadatas": [[item[1] for item in filtered]],
        "distances": [[item[2] for item in filtered]]
    }
