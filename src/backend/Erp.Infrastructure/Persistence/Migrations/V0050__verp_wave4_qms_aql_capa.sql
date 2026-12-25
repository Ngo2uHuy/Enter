-- capability: QMS-01, QMS-02, QMS-03, QMS-04
-- Wave 4 (VErp QMS Suite): Quality Standards & Error Catalog, AQL ISO 2859-1 Sampling Rules, CAPA Actions, Customer Quality Complaints.

CREATE TABLE qms.quality_standard (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    standard_code text NOT NULL CHECK (length(standard_code) BETWEEN 1 AND 64),
    standard_name text NOT NULL CHECK (length(standard_name) BETWEEN 1 AND 200),
    error_code text NOT NULL CHECK (length(error_code) BETWEEN 1 AND 64),
    severity text NOT NULL CHECK (severity IN ('critical', 'major', 'minor')),
    tolerance_spec text NOT NULL CHECK (length(tolerance_spec) BETWEEN 1 AND 200),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, standard_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE qms.aql_sampling_rule (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    rule_code text NOT NULL CHECK (length(rule_code) BETWEEN 1 AND 64),
    lot_min int NOT NULL CHECK (lot_min >= 1),
    lot_max int NOT NULL CHECK (lot_max >= lot_min),
    inspection_level text NOT NULL CHECK (inspection_level IN ('I', 'II', 'III')),
    aql_level numeric(28,8) NOT NULL CHECK (aql_level > 0),
    sample_size int NOT NULL CHECK (sample_size >= 1),
    accept_num int NOT NULL CHECK (accept_num >= 0),
    reject_num int NOT NULL CHECK (reject_num > accept_num),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, rule_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE qms.capa_action (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    capa_no text NOT NULL CHECK (length(capa_no) BETWEEN 1 AND 64),
    source_batch_no text NOT NULL CHECK (length(source_batch_no) BETWEEN 1 AND 64),
    disposition text NOT NULL CHECK (disposition IN ('rework', 'scrap', 'return_vendor', 'concession')),
    root_cause text NOT NULL CHECK (length(root_cause) BETWEEN 1 AND 500),
    corrective_plan text NOT NULL CHECK (length(corrective_plan) BETWEEN 1 AND 500),
    due_date date NOT NULL,
    status text NOT NULL CHECK (status IN ('open', 'in_progress', 'verified_closed')),
    created_by uuid NOT NULL,
    verified_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, capa_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE qms.customer_complaint (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    complaint_no text NOT NULL CHECK (length(complaint_no) BETWEEN 1 AND 64),
    customer_code text NOT NULL CHECK (length(customer_code) BETWEEN 1 AND 64),
    sales_order_ref text NOT NULL CHECK (length(sales_order_ref) BETWEEN 1 AND 64),
    defect_summary text NOT NULL CHECK (length(defect_summary) BETWEEN 1 AND 500),
    linked_capa_no text NULL,
    status text NOT NULL CHECK (status IN ('open', 'investigating', 'resolved')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, complaint_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE ROW LEVEL SECURITY & Policies
ALTER TABLE qms.quality_standard ENABLE ROW LEVEL SECURITY;
ALTER TABLE qms.quality_standard FORCE ROW LEVEL SECURITY;
CREATE POLICY qms_quality_standard_iso ON qms.quality_standard
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE qms.aql_sampling_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE qms.aql_sampling_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY qms_aql_sampling_rule_iso ON qms.aql_sampling_rule
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE qms.capa_action ENABLE ROW LEVEL SECURITY;
ALTER TABLE qms.capa_action FORCE ROW LEVEL SECURITY;
CREATE POLICY qms_capa_action_iso ON qms.capa_action
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE qms.customer_complaint ENABLE ROW LEVEL SECURITY;
ALTER TABLE qms.customer_complaint FORCE ROW LEVEL SECURITY;
CREATE POLICY qms_customer_complaint_iso ON qms.customer_complaint
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON
    qms.quality_standard,
    qms.aql_sampling_rule,
    qms.capa_action,
    qms.customer_complaint
TO erp_app;
