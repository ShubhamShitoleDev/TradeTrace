
from tradetrace_ai.rag.vector_store import (
    get_collection,
    search_chunks
)


TEST_CASES = [
    (
        "insufficient_margin",
        "Why was my order rejected due to insufficient funds?",
        "Insufficient Margin"
    ),
    (
        "invalid_symbol",
        "The exchange does not recognize my instrument",
        "Invalid Symbol"
    ),
    (
        "invalid_quantity",
        "My order quantity violates trading limits",
        "Invalid Order Quantity"
    )
]


def test_top_1_retrieval():
    collection = get_collection()

    for test_name, query, expected_title in TEST_CASES:
        results = search_chunks(
            collection,
            query,
            n_results=1,
            max_distance=0.40
        )

        titles = [
            metadata["title"]
            for metadata in results["metadatas"][0]
        ]

        print(f"\n{test_name}: {titles}")

        assert any(
            expected_title in title
            for title in titles
        ), f"Expected {expected_title}, got {titles}"


def test_top_3_retrieval():
    collection = get_collection()

    for test_name, query, expected_title in TEST_CASES:
        results = search_chunks(
            collection,
            query,
            n_results=3,
            max_distance=0.40
        )

        titles = [
            metadata["title"]
            for metadata in results["metadatas"][0]
        ]

        print(f"\n{test_name}: {titles}")

        assert any(
            expected_title in title
            for title in titles
        ), f"Expected {expected_title}, got {titles}"
