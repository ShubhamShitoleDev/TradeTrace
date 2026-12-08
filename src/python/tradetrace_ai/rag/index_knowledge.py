
from pathlib import Path

from tradetrace_ai.rag.chunker import split_by_heading
from tradetrace_ai.rag.document_loader import load_document
from tradetrace_ai.rag.vector_store import (
    get_collection,
    replace_source_chunks
)


PROJECT_ROOT = Path(__file__).resolve().parents[4]

KNOWLEDGE_BASE = (
    PROJECT_ROOT / "knowledge-base" / "reject-codes"
)


def index_knowledge_base():
    collection = get_collection()

    markdown_files = sorted(
        KNOWLEDGE_BASE.glob("*.md")
    )

    if not markdown_files:
        print("No Markdown files found.")
        return

    total_chunks = 0

    for file_path in markdown_files:
        print(f"\nIndexing: {file_path.name}")

        document = load_document(str(file_path))

        chunks = split_by_heading(
            document=document,
            source=file_path.name
        )

        if not chunks:
            print("No sections found. Skipping file.")
            continue

        replace_source_chunks(
            collection=collection,
            chunks=chunks
        )

        total_chunks += len(chunks)

        print(f"Indexed {len(chunks)} sections.")

    print("\nKnowledge-base indexing completed.")
    print(f"Total indexed sections: {total_chunks}")
    print(f"Collection records: {collection.count()}")


if __name__ == "__main__":
    index_knowledge_base()
