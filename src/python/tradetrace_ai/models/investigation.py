from enum import Enum

from pydantic import BaseModel, Field


class AnomalyType(str, Enum):
    ORDER_REJECTED = "OrderRejected"
    MISSING_ACKNOWLEDGEMENT = "MissingAcknowledgement"
    SEQUENCE_GAP = "SequenceGap"


class InvestigationRequest(BaseModel):
    order_id: str = Field(min_length=1)
    anomaly: AnomalyType
    reason: str = Field(min_length=3)