
from tradetrace_ai.rag.investigation_pipeline import (
    investigate_with_rag
)


def main():
    query = "Why was my order rejected because the submitted instrument symbol is invalid?"

    result = investigate_with_rag(query, n_results=1)

    print("\nQUESTION:")
    print(result["query"])

    print("\nROOT CAUSE STATUS:")
    print(result["investigation"]["root_cause_status"])

    print("\nINVESTIGATION:")
    print(result["investigation"])

    print("\nSOURCES:")
    for source in result["sources"]:
        print("-", source["title"])


if __name__ == "__main__":
    main()
