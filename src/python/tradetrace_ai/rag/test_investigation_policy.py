
from unittest.mock import patch

from tradetrace_ai.rag.investigation_pipeline import (
    investigate_with_rag,
    validate_possible_causes,
    validate_investigation_steps
)


def test_llm_cannot_confirm_root_cause():
    fake_investigation = {
        "root_cause_status": "Confirmed",
        "confirmed_cause": "Insufficient margin",
        "possible_causes": [],
        "evidence": [],
        "investigation_steps": []
    }

    with (
        patch(
            "tradetrace_ai.rag.investigation_pipeline.get_collection"
        ),
        patch(
            "tradetrace_ai.rag.investigation_pipeline.search_chunks",
            return_value={
                "documents": [["Sample knowledge"]],
                "metadatas": [[
                    {
                        "source": "test.md",
                        "title": "1. Insufficient Margin"
                    }
                ]],
                "distances": [[0.2]]
            }
        ),
        patch(
            "tradetrace_ai.rag.investigation_pipeline.generate_investigation",
            return_value=fake_investigation
        )
    ):
        result = investigate_with_rag("Why was my order rejected?")

    assert result["investigation"]["root_cause_status"] == "Unknown"
    assert result["investigation"]["confirmed_cause"] is None


def test_valid_possible_cause_section_is_preserved():
    investigation = {
        "possible_causes": [
            {
                "cause": "Insufficient margin",
                "description": "Available margin is insufficient.",
                "source": "test.md, Section 1. Insufficient Margin"
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    result = validate_possible_causes(
        investigation,
        retrieved_sources
    )

    assert len(result["possible_causes"]) == 1


def test_invalid_section_is_removed():
    investigation = {
        "possible_causes": [
            {
                "cause": "Invalid quantity",
                "description": "Order quantity is invalid.",
                "source": "test.md, Section 999"
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    result = validate_possible_causes(
        investigation,
        retrieved_sources
    )

    assert result["possible_causes"] == []


def test_unretrieved_source_is_removed():
    investigation = {
        "possible_causes": [
            {
                "cause": "Invalid quantity",
                "description": "Order quantity is invalid.",
                "source": "unknown.md, Section 2. Invalid Quantity"
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    result = validate_possible_causes(
        investigation,
        retrieved_sources
    )

    assert result["possible_causes"] == []


def test_missing_section_reference_is_removed():
    investigation = {
        "possible_causes": [
            {
                "cause": "Insufficient margin",
                "description": "Available margin is insufficient.",
                "source": "test.md"
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    result = validate_possible_causes(
        investigation,
        retrieved_sources
    )

    assert result["possible_causes"] == []


def test_malformed_possible_cause_is_removed():
    investigation = {
        "possible_causes": [
            "Invalid cause",
            None,
            {
                "cause": "Missing source",
                "description": "No source provided."
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    result = validate_possible_causes(
        investigation,
        retrieved_sources
    )

    assert result["possible_causes"] == []


def test_valid_investigation_step_is_preserved():
    investigation = {
        "investigation_steps": [
            {
                "step": "Check available account margin.",
                "source": "test.md, Section 1. Insufficient Margin",
                "supporting_quote": "Available margin must support the requested order."
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    retrieved_documents = [
        "Available margin must support the requested order."
    ]

    result = validate_investigation_steps(
        investigation,
        retrieved_sources,
        retrieved_documents
    )

    assert len(result["investigation_steps"]) == 1


def test_unsupported_investigation_step_is_removed():
    investigation = {
        "investigation_steps": [
            {
                "step": "Verify the requested order quantity.",
                "source": "test.md, Section 1. Insufficient Margin",
                "supporting_quote": "Verify the requested order quantity."
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    retrieved_documents = [
        "Available margin must support the requested order."
    ]

    result = validate_investigation_steps(
        investigation,
        retrieved_sources,
        retrieved_documents
    )

    assert result["investigation_steps"] == []


def test_step_with_invalid_source_is_removed():
    investigation = {
        "investigation_steps": [
            {
                "step": "Check available margin.",
                "source": "unknown.md, Section 1. Insufficient Margin",
                "supporting_quote": "Available margin must support the requested order."
            }
        ]
    }

    retrieved_sources = [
        {
            "source": "test.md",
            "title": "1. Insufficient Margin"
        }
    ]

    retrieved_documents = [
        "Available margin must support the requested order."
    ]

    result = validate_investigation_steps(
        investigation,
        retrieved_sources,
        retrieved_documents
    )

    assert result["investigation_steps"] == []

