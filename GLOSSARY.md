# Billing Portal MCP Demo

A POC MCP server exposing bill-analysis tools over static billing data for a telecommunications billing portal.

## Language

**Bill**:
One monthly billing statement for the Customer, identified by its billing month, with a Total and a list of BillLineItems. Mirrors the target system's `tBill` table.
_Avoid_: Invoice, statement

**Current Bill**:
The Bill with the most recent month present in the dataset — regardless of what today's real-world date is. Not necessarily the current calendar month.
_Avoid_: Latest bill, this month's bill (ambiguous once sample data can lag behind real time)

**BillLineItem**:
A single charge entry belonging to a Bill. Mirrors the target system's `tBillDetails` table. Comes in two kinds: RecurringCharge and CallCharge.
_Avoid_: Line item (without "Bill" prefix, when context is ambiguous), charge

**RecurringCharge**:
A BillLineItem representing a non-call charge on the Bill (e.g. plan/subscription fee).

**CallCharge**:
A BillLineItem representing a single billed phone call, carrying its own Timestamp, CallerName, CallerNumber, DialledNumber, DurationSeconds, and Cost. CallerName/CallerNumber identify which of the Customer's internal extensions (a deskphone or a sales rep's mobile) placed the call — denormalized onto the CallCharge itself, not a managed roster, mirroring how the target `tBillDetails` stores call rows.
_Avoid_: Call record, CDR

**Customer**:
The single hardcoded account this POC's data belongs to — a business with multiple phone lines (deskphones and mobiles issued to staff), not a residential single-line account. No multi-customer selection in this demo.
_Avoid_: Account holder, subscriber (implies single-line residential)
