
from fastapi import APIRouter, HTTPException

from tradetrace_ai.models.investigation import InvestigationRequest
from tradetrace_ai.rag.investigation_pipeline import (
    investigate_with_rag
)

router = APIRouter()


@router.get("/health")
def health_check():
    return {
        "service": "TradeTrace AI",
        "status": "healthy"
    }


@router.post("/investigate")
def investigate(request: InvestigationRequest):
    try:
        query = (
            f"Order ID: {request.order_id}\n"
            f"Anomaly: {request.anomaly.value}\n"
            f"Reason: {request.reason}"
        )

        result = investigate_with_rag(query)

        return {
            "order_id": request.order_id,
            "anomaly": request.anomaly.value,
            "reason": request.reason,
            "root_cause_status": result["investigation"]["root_cause_status"],
            "investigation": result["investigation"],
            "sources": result["sources"]
        }

    except Exception as exc:
        raise HTTPException(
            status_code=500,
            detail=f"Investigation failed: {str(exc)}"
        ) from exc
