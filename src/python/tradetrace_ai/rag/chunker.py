
import re
from pathlib import Path


def split_by_heading(
    document: str,
    source: str
) -> list[dict]:

    sections = re.split(
        r"(?=^## )",
        document,
        flags=re.MULTILINE
    )

    chunks = []

    for section in sections:
        section = section.strip()

        if not section:
            continue

        heading_match = re.match(r"^## (.+)", section)

        if not heading_match:
            continue

        title = heading_match.group(1).strip()

        chunks.append({
            "chunk_id": len(chunks) + 1,
            "title": title,
            "content": section,
            "source": Path(source).name,
            "category": "reject-code"
        })

    return chunks
