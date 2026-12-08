
# FIX Order Rejection Knowledge Base

## 1. Insufficient Margin

Description:

An order may be rejected when the available account margin
is insufficient to support the requested order.

Possible Causes:
- Insufficient available buying power.
- Margin requirement exceeds available funds.
- Existing positions consume available margin.

Investigation Steps:
- Check the account's available margin.
- Review existing open positions and their margin usage.
- Compare the required margin with available buying power.
- Check the broker or exchange rejection response.

## 2. Invalid Order Quantity

Description:

An order may be rejected when the requested quantity
does not satisfy the instrument's trading rules.

Possible Causes:
- Quantity is zero or negative.
- Quantity exceeds permitted limits.
- Quantity violates the instrument's lot size.

Investigation Steps:
- Verify the submitted order quantity.
- Check the instrument's minimum and maximum quantity limits.
- Verify the instrument's required lot size.
- Review exchange quantity restrictions.

## 3. Invalid Symbol

Description:

An order may be rejected when the submitted
instrument symbol is unknown or invalid.

Possible Causes:
- Incorrect symbol.
- Unsupported instrument.
- Expired or inactive contract.

Investigation Steps:
- Verify the submitted instrument symbol.
- Check the instrument master for the symbol.
- Confirm that the instrument or contract is active.
- Check whether the instrument is supported by the broker or exchange.
