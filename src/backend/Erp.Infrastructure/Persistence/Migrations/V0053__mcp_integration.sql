-- capability: INT-02
-- V0053: MCP (Model Context Protocol) Server scoped API tokens & audit logs for external AI/agent integrations.

-- scope: control-plane (chỉ ánh xạ token_hash -> tenant/company để định tuyến xác thực Bearer trước khi mở RLS; không chứa dữ liệu nghiệp vụ hay secret thô)
CREATE TABLE integration.mcp_token_directory (
    token_hash text PRIMARY KEY CHECK (length(token_hash) = 64),
    token_id uuid NOT NULL UNIQUE,
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE integration.mcp_client_token (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 128),
    token_prefix text NOT NULL CHECK (length(token_prefix) BETWEEN 8 AND 32),
    token_hash text NOT NULL CHECK (length(token_hash) = 64),
    allowed_scopes text[] NOT NULL CHECK (cardinality(allowed_scopes) >= 1),
    expires_at timestamptz NULL,
    revoked_at timestamptz NULL,
    last_used_at timestamptz NULL,
    created_by uuid NOT NULL,
    revoked_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, token_hash),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE integration.mcp_audit_log (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    token_id uuid NOT NULL,
    token_prefix text NOT NULL CHECK (length(token_prefix) BETWEEN 8 AND 32),
    rpc_method text NOT NULL CHECK (length(rpc_method) BETWEEN 1 AND 64),
    tool_name text NULL CHECK (tool_name IS NULL OR length(tool_name) BETWEEN 1 AND 128),
    status text NOT NULL CHECK (status IN ('ok', 'error', 'denied')),
    error_code text NULL CHECK (error_code IS NULL OR length(error_code) BETWEEN 1 AND 64),
    duration_ms integer NOT NULL DEFAULT 0 CHECK (duration_ms >= 0),
    correlation_id text NOT NULL CHECK (length(correlation_id) BETWEEN 1 AND 128),
    created_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE INDEX mcp_client_token_company_ix ON integration.mcp_client_token (tenant_id, company_id, created_at DESC);
CREATE INDEX mcp_audit_log_company_ix ON integration.mcp_audit_log (tenant_id, company_id, created_at DESC);

ALTER TABLE integration.mcp_token_directory ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration.mcp_token_directory FORCE ROW LEVEL SECURITY;
CREATE POLICY int_mcp_token_directory_iso ON integration.mcp_token_directory
    USING (
        NULLIF(current_setting('erp.cell_id', true), '') IS NOT NULL
        OR (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    )
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE integration.mcp_client_token ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration.mcp_client_token FORCE ROW LEVEL SECURITY;
CREATE POLICY int_mcp_client_token_iso ON integration.mcp_client_token
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE integration.mcp_audit_log ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration.mcp_audit_log FORCE ROW LEVEL SECURITY;
CREATE POLICY int_mcp_audit_log_iso ON integration.mcp_audit_log
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE, DELETE ON integration.mcp_token_directory TO erp_app;
GRANT SELECT, INSERT, UPDATE ON
    integration.mcp_client_token,
    integration.mcp_audit_log
TO erp_app;
