# Mirror the target tBill/tBillDetails schema in the domain model

The static demo data could have modeled a Bill as a flat total plus a separate list of calls. Instead, `BillLineItem` is a single concept with two kinds — `RecurringCharge` and `CallCharge` — directly mirroring the target system's `tBill`/`tBillDetails` tables. This is deliberate: this POC is expected to be swapped onto a real database later, and keeping the in-memory shape aligned with the target schema now avoids a remodel when that happens.
