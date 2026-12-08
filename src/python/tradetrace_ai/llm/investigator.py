
import json
import ollama

LLM_MODEL = "llama3.1:8b"


def generate_investigation(
    query: str,
    context: str
) -> dict:
    """
    Generate a structured, source-attributed investigation.
    """

    system_prompt = """
    You are TradeTrace, a local trading incident investigation assistant.

    Return only valid JSON with exactly these fields:
    {
        "root_cause_status": "Unknown",
        "confirmed_cause": null,
        "possible_causes": [],
        "evidence": [],
        "investigation_steps": []
    }

    ROOT CAUSE POLICY
    1. Always return root_cause_status as "Unknown".
    2. Always return confirmed_cause as null.
    3. You do not have actual incident logs or FIX evidence.
    4. Knowledge-base content alone cannot prove an incident's root cause.

    POSSIBLE CAUSES
    5. Suggest causes only when supported by retrieved context.
    6. Every cause must contain cause, description and source.
    7. Source must identify the exact retrieved document and section.
    8. Use this format:
       "filename.md, Section Exact Section Title"
    9. The section title must exactly match a retrieved context topic.
    10. Never invent causes or source references.

    EVIDENCE
    11. Knowledge-base content is not actual incident evidence.
    12. Return an empty evidence array when actual incident evidence
        has not been provided.

    INVESTIGATION STEPS
    13. Every step must be a JSON object containing:
        - step
        - source
        - supporting_quote
    14. Source must identify the exact retrieved document and section.
    15. supporting_quote must be copied verbatim from that section.
    16. Keep the quote short and relevant to the proposed step.
    17. Do not paraphrase or invent supporting quotes.
    18. Suggest only steps directly relevant to the investigation question.
    19. Do not add generic troubleshooting steps.
    20. Do not introduce checks for unrelated failure categories.
    21. If no relevant step is supported by a direct quote,
        return an empty investigation_steps array.

    GENERAL
    22. Do not invent missing information.
    23. Do not use knowledge outside the retrieved context.
    24. Return valid JSON only. No Markdown or explanatory text.
    """

    prompt = f"""
    Investigation question:
    {query}

    Retrieved knowledge-base context:
    {context}

    Analyse the question using only the retrieved context.

    For every possible cause and investigation step,
    provide the exact source document and section.

    For every investigation step, include a short supporting_quote
    copied verbatim from its source section.

    Return the investigation result in the required JSON format.
    """

    response = ollama.generate(
        model=LLM_MODEL,
        system=system_prompt,
        prompt=prompt,
        format="json"
    )

    return json.loads(response.response)
