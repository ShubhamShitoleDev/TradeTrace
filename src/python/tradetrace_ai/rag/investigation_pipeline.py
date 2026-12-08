
from tradetrace_ai.rag.vector_store import (
    get_collection,
    search_chunks
)
from tradetrace_ai.llm.investigator import (
    generate_investigation
)


def _parse_source_reference(source_reference: str):
    """
    Parse references in this format:
    filename.md, Section Exact Section Title
    """

    if not isinstance(source_reference, str):
        return None

    parts = source_reference.split(",", 1)

    if len(parts) != 2:
        return None

    filename = parts[0].strip()
    section = parts[1].strip()

    if section.startswith("Section"):
        section = section.removeprefix("Section").strip()
    elif section.startswith("Topic:"):
        section = section.removeprefix("Topic:").strip()
    else:
        return None

    if not filename or not section:
        return None

    return filename, section


def validate_possible_causes(
    investigation: dict,
    retrieved_sources: list[dict]
) -> dict:
    """
    Keep causes that reference an actually retrieved section.
    """

    valid_source_sections = {
        (
            source.get("source"),
            source.get("title")
        )
        for source in retrieved_sources
    }

    valid_causes = []

    for cause in investigation.get("possible_causes", []):
        if not isinstance(cause, dict):
            continue

        reference = _parse_source_reference(
            cause.get("source", "")
        )

        if reference in valid_source_sections:
            valid_causes.append(cause)

    investigation["possible_causes"] = valid_causes

    return investigation


def validate_investigation_steps(
    investigation: dict,
    retrieved_sources: list[dict],
    retrieved_documents: list[str]
) -> dict:
    """
    Keep steps only when their source section was retrieved
    and their supporting quote exists in that document.
    """

    valid_sections = {}

    for metadata, document in zip(
        retrieved_sources,
        retrieved_documents
    ):
        key = (
            metadata.get("source"),
            metadata.get("title")
        )

        normalized_document = " ".join(document.split())

        valid_sections[key] = normalized_document

    valid_steps = []

    for step in investigation.get("investigation_steps", []):
        if not isinstance(step, dict):
            continue

        step_text = step.get("step")
        supporting_quote = step.get("supporting_quote")

        if not isinstance(step_text, str) or not step_text.strip():
            continue

        if not isinstance(supporting_quote, str) or not supporting_quote.strip():
            continue

        reference = _parse_source_reference(
            step.get("source", "")
        )

        if reference not in valid_sections:
            continue

        normalized_quote = " ".join(supporting_quote.split())

        if normalized_quote not in valid_sections[reference]:
            continue

        valid_steps.append(step)

    investigation["investigation_steps"] = valid_steps

    return investigation


def investigate_with_rag(
    query: str,
    n_results: int = 3
) -> dict:
    """
    Retrieve knowledge and generate a validated investigation.
    """

    # Step 1: Connect to ChromaDB
    collection = get_collection()

    # Step 2: Retrieve relevant knowledge
    results = search_chunks(
        collection,
        query,
        n_results=n_results
    )

    retrieved_sources = results["metadatas"][0]
    retrieved_documents = results["documents"][0]
    retrieved_distances = results["distances"][0]

    # Step 3: Print retrieval debug information
    print("\nRETRIEVAL DEBUG:")

    for metadata, distance in zip(
        retrieved_sources,
        retrieved_distances
    ):
        print(
            f"Source: {metadata['title']} | "
            f"Distance: {distance:.4f}"
        )

    # Step 4: Prepare context
    context_parts = []

    for metadata, document in zip(
        retrieved_sources,
        retrieved_documents
    ):
        context_parts.append(
            f"Source: {metadata['source']}\n"
            f"Topic: {metadata['title']}\n"
            f"Content:\n{document}"
        )

    context = "\n\n---\n\n".join(context_parts)

    # Step 5: Generate structured investigation
    investigation = generate_investigation(
        query=query,
        context=context
    )

    # Step 6: Enforce root-cause policy
    investigation["root_cause_status"] = "Unknown"
    investigation["confirmed_cause"] = None
    investigation["evidence"] = []

    # Step 7: Validate possible causes
    investigation = validate_possible_causes(
        investigation,
        retrieved_sources
    )

    # Step 8: Validate investigation steps
    investigation = validate_investigation_steps(
        investigation,
        retrieved_sources,
        retrieved_documents
    )

    # Step 9: Return complete investigation
    return {
        "query": query,
        "investigation": investigation,
        "sources": retrieved_sources
    }
