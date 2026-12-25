-- capability: PUR-01, PUR-02, PUR-03, SAL-01, SAL-03, SAL-06
-- Wave 5 (VErp Purchasing & Sales Suite): Purchase Suggestions, Vendor Quote Comparisons, Outsource POs, Tiered Price Rules, Order Completion Vouchers.

CREATE TABLE purchasing.purchase_suggestion (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    suggest_no text NOT NULL CHECK (length(suggest_no) BETWEEN 1 AND 64),
    source_ref text NOT NULL CHECK (length(source_ref) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    suggested_qty numeric(28,8) NOT NULL CHECK (suggested_qty > 0),
    best_vendor_code text NULL,
    best_unit_price numeric(28,8) NULL CHECK (best_unit_price IS NULL OR best_unit_price >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'converted_po')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, suggest_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE purchasing.outsource_po (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    po_no text NOT NULL CHECK (length(po_no) BETWEEN 1 AND 64),
    outsource_req_no text NOT NULL CHECK (length(outsource_req_no) BETWEEN 1 AND 64),
    vendor_code text NOT NULL CHECK (length(vendor_code) BETWEEN 1 AND 64),
    service_fee_vnd numeric(28,8) NOT NULL CHECK (service_fee_vnd >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'completed')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, po_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE sales.price_tier_rule (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    rule_code text NOT NULL CHECK (length(rule_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    min_qty numeric(28,8) NOT NULL CHECK (min_qty > 0),
    unit_price numeric(28,8) NOT NULL CHECK (unit_price >= 0),
    discount_pct numeric(28,8) NOT NULL DEFAULT 0 CHECK (discount_pct >= 0 AND discount_pct <= 100),
    net_unit_price numeric(28,8) NOT NULL CHECK (net_unit_price >= 0),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, rule_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE sales.order_completion_voucher (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    voucher_no text NOT NULL CHECK (length(voucher_no) BETWEEN 1 AND 64),
    sales_order_no text NOT NULL CHECK (length(sales_order_no) BETWEEN 1 AND 64),
    customer_code text NOT NULL CHECK (length(customer_code) BETWEEN 1 AND 64),
    accepted_amount_vnd numeric(28,8) NOT NULL CHECK (accepted_amount_vnd >= 0),
    completion_date date NOT NULL,
    status text NOT NULL CHECK (status IN ('draft', 'confirmed')),
    created_by uuid NOT NULL,
    confirmed_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, voucher_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE ROW LEVEL SECURITY & Policies
ALTER TABLE purchasing.purchase_suggestion ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.purchase_suggestion FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_purchase_suggestion_iso ON purchasing.purchase_suggestion
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE purchasing.outsource_po ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.outsource_po FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_outsource_po_iso ON purchasing.outsource_po
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE sales.price_tier_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.price_tier_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_price_tier_rule_iso ON sales.price_tier_rule
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE sales.order_completion_voucher ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.order_completion_voucher FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_order_completion_voucher_iso ON sales.order_completion_voucher
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON
    purchasing.purchase_suggestion,
    purchasing.outsource_po,
    sales.price_tier_rule,
    sales.order_completion_voucher
TO erp_app;
