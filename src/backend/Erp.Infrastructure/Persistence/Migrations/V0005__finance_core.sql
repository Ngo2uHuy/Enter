-- capability: FIN-01, FIN-02, FIN-03, FIN-04, FIN-06, FIN-07, MDM-06
-- V0005: lõi sổ cái. journal header không partition, khóa (tenant, company, journal); journal_line partition tháng theo
-- posting_date, PK (tenant, company, posting_date, journal, line_no), FK composite tới header gồm date/ledger (DECISIONS §3).
-- Cân bằng kiểm bằng constraint trigger DEFERRABLE INITIALLY DEFERRED trên header khi chuyển posted (BLUEPRINT §4);
-- chặn INSERT thẳng posted, chặn sửa line khi parent posted, posted bất biến; chuyển posted chỉ qua finance.post_journal.
-- Lỗi nghiệp vụ dùng SQLSTATE lớp ER (ERB01 rule, ERC01 conflict, ERN01 not found) với MESSAGE là code ổn định.

CREATE TABLE finance.ledger (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  ledger_type text NOT NULL,
  accounting_standard text NOT NULL,
  functional_currency text NOT NULL REFERENCES platform.currency (code),
  state text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ledger_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ledger_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT ledger_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT ledger_type_ck CHECK (ledger_type IN ('primary', 'secondary', 'statutory')),
  CONSTRAINT ledger_state_ck CHECK (state IN ('active', 'inactive'))
);

-- Kỳ theo ledger. Chồng lấn kỳ được kiểm bởi command FIN-02 dưới khóa ledger (exclusion constraint cần btree_gist).
CREATE TABLE finance.fiscal_period (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  fiscal_year bigint NOT NULL,
  period_no bigint NOT NULL,
  start_date date NOT NULL,
  end_date date NOT NULL,
  state text NOT NULL DEFAULT 'open',
  closed_by uuid,
  closed_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT fiscal_period_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT fiscal_period_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT fiscal_period_start_uq UNIQUE (tenant_id, company_id, ledger_id, start_date),
  CONSTRAINT fiscal_period_no_uq UNIQUE (tenant_id, company_id, ledger_id, fiscal_year, period_no),
  CONSTRAINT fiscal_period_dates_ck CHECK (end_date >= start_date),
  CONSTRAINT fiscal_period_state_ck CHECK (state IN ('open', 'soft_closed', 'closed'))
);

CREATE TABLE finance.account (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  account_type text NOT NULL,
  normal_side text NOT NULL,
  postable boolean NOT NULL DEFAULT true,
  status text NOT NULL DEFAULT 'active',
  effective_from date NOT NULL,
  effective_to date,
  parent_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT account_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT account_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT account_parent_fk FOREIGN KEY (tenant_id, company_id, parent_id) REFERENCES finance.account (tenant_id, company_id, id),
  CONSTRAINT account_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT account_type_ck CHECK (account_type IN ('asset', 'liability', 'equity', 'revenue', 'expense', 'off_balance')),
  CONSTRAINT account_side_ck CHECK (normal_side IN ('debit', 'credit')),
  CONSTRAINT account_status_ck CHECK (status IN ('active', 'inactive')),
  CONSTRAINT account_effective_ck CHECK (effective_to IS NULL OR effective_to >= effective_from)
);

CREATE TABLE finance.dimension_type (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  status text NOT NULL DEFAULT 'active',
  CONSTRAINT dimension_type_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT dimension_type_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT dimension_type_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT dimension_type_status_ck CHECK (status IN ('active', 'inactive'))
);

CREATE TABLE finance.dimension_value (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  dimension_type_id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  status text NOT NULL DEFAULT 'active',
  CONSTRAINT dimension_value_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT dimension_value_type_fk FOREIGN KEY (tenant_id, company_id, dimension_type_id) REFERENCES finance.dimension_type (tenant_id, company_id, id),
  CONSTRAINT dimension_value_code_uq UNIQUE (tenant_id, company_id, dimension_type_id, code),
  CONSTRAINT dimension_value_status_ck CHECK (status IN ('active', 'inactive'))
);

-- Tổ hợp dimension bất biến, dùng chung giữa các dòng; set_hash = sha256 của value id đã sắp xếp.
CREATE TABLE finance.dimension_set (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  set_hash text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT dimension_set_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT dimension_set_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT dimension_set_hash_uq UNIQUE (tenant_id, company_id, set_hash)
);

CREATE TABLE finance.dimension_set_member (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  dimension_set_id uuid NOT NULL,
  dimension_type_id uuid NOT NULL,
  dimension_value_id uuid NOT NULL,
  CONSTRAINT dimension_set_member_pk PRIMARY KEY (tenant_id, company_id, dimension_set_id, dimension_type_id),
  CONSTRAINT dimension_set_member_set_fk FOREIGN KEY (tenant_id, company_id, dimension_set_id) REFERENCES finance.dimension_set (tenant_id, company_id, id),
  CONSTRAINT dimension_set_member_value_fk FOREIGN KEY (tenant_id, company_id, dimension_value_id) REFERENCES finance.dimension_value (tenant_id, company_id, id)
);

CREATE TABLE finance.account_dimension_rule (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  account_id uuid NOT NULL,
  dimension_type_id uuid NOT NULL,
  required boolean NOT NULL DEFAULT true,
  CONSTRAINT account_dimension_rule_pk PRIMARY KEY (tenant_id, company_id, account_id, dimension_type_id),
  CONSTRAINT account_dimension_rule_account_fk FOREIGN KEY (tenant_id, company_id, account_id) REFERENCES finance.account (tenant_id, company_id, id),
  CONSTRAINT account_dimension_rule_type_fk FOREIGN KEY (tenant_id, company_id, dimension_type_id) REFERENCES finance.dimension_type (tenant_id, company_id, id)
);

CREATE TABLE finance.journal (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  posting_date date NOT NULL,
  journal_type text NOT NULL,
  state text NOT NULL,
  document_number text,
  description text NOT NULL,
  reference text,
  functional_currency text NOT NULL REFERENCES platform.currency (code),
  functional_scale bigint NOT NULL,
  policy_version text NOT NULL,
  reversal_of_journal_id uuid,
  reason text,
  created_by uuid NOT NULL,
  created_at timestamptz NOT NULL,
  submitted_by uuid,
  submitted_at timestamptz,
  approved_by uuid,
  approved_at timestamptz,
  rejected_by uuid,
  rejected_at timestamptz,
  posted_by uuid,
  posted_at timestamptz,
  cancelled_by uuid,
  cancelled_at timestamptz,
  row_version bigint NOT NULL DEFAULT 1,
  updated_at timestamptz NOT NULL,
  CONSTRAINT journal_pk PRIMARY KEY (tenant_id, company_id, id),
  -- Khóa tham chiếu cho journal_line (gồm posting_date + ledger để line nằm đúng partition/ledger của header).
  CONSTRAINT journal_line_ref_uq UNIQUE (tenant_id, company_id, id, posting_date, ledger_id),
  CONSTRAINT journal_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT journal_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id) REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT journal_reversal_fk FOREIGN KEY (tenant_id, company_id, reversal_of_journal_id) REFERENCES finance.journal (tenant_id, company_id, id),
  CONSTRAINT journal_type_ck CHECK (journal_type IN ('manual', 'automatic', 'reversal')),
  CONSTRAINT journal_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'posted', 'rejected', 'cancelled')),
  CONSTRAINT journal_scale_ck CHECK (functional_scale BETWEEN 0 AND 8),
  CONSTRAINT journal_reversal_ck CHECK ((journal_type = 'reversal') = (reversal_of_journal_id IS NOT NULL)),
  CONSTRAINT journal_posted_ck CHECK (state <> 'posted' OR (document_number IS NOT NULL AND posted_by IS NOT NULL AND posted_at IS NOT NULL))
);
CREATE UNIQUE INDEX journal_document_number_uq ON finance.journal (tenant_id, company_id, document_number) WHERE document_number IS NOT NULL;
CREATE UNIQUE INDEX journal_reversal_once_uq ON finance.journal (tenant_id, company_id, reversal_of_journal_id)
  WHERE reversal_of_journal_id IS NOT NULL AND state NOT IN ('cancelled', 'rejected');
CREATE INDEX journal_list_ix ON finance.journal (tenant_id, company_id, created_at DESC, id DESC);
CREATE INDEX journal_posting_date_ix ON finance.journal (tenant_id, company_id, ledger_id, posting_date);

CREATE TABLE finance.journal_line (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  posting_date date NOT NULL,
  journal_id uuid NOT NULL,
  line_no bigint NOT NULL,
  ledger_id uuid NOT NULL,
  account_id uuid NOT NULL,
  dimension_set_id uuid,
  description text,
  debit numeric(28, 8) NOT NULL DEFAULT 0,
  credit numeric(28, 8) NOT NULL DEFAULT 0,
  functional_scale bigint NOT NULL,
  transaction_currency text NOT NULL REFERENCES platform.currency (code),
  transaction_debit numeric(28, 8) NOT NULL DEFAULT 0,
  transaction_credit numeric(28, 8) NOT NULL DEFAULT 0,
  transaction_scale bigint NOT NULL,
  exchange_rate numeric(28, 12) NOT NULL,
  rate_quote_basis text NOT NULL,
  rate_type text,
  rate_date date,
  created_at timestamptz NOT NULL,
  CONSTRAINT journal_line_pk PRIMARY KEY (tenant_id, company_id, posting_date, journal_id, line_no),
  CONSTRAINT journal_line_header_fk FOREIGN KEY (tenant_id, company_id, journal_id, posting_date, ledger_id)
    REFERENCES finance.journal (tenant_id, company_id, id, posting_date, ledger_id),
  CONSTRAINT journal_line_account_fk FOREIGN KEY (tenant_id, company_id, account_id) REFERENCES finance.account (tenant_id, company_id, id),
  CONSTRAINT journal_line_dimension_set_fk FOREIGN KEY (tenant_id, company_id, dimension_set_id) REFERENCES finance.dimension_set (tenant_id, company_id, id),
  CONSTRAINT journal_line_side_ck CHECK (debit >= 0 AND credit >= 0 AND (debit > 0) <> (credit > 0)),
  CONSTRAINT journal_line_txn_side_ck CHECK (transaction_debit >= 0 AND transaction_credit >= 0),
  -- Số tiền đúng minor unit theo scale snapshot (BLUEPRINT §3 Money).
  CONSTRAINT journal_line_scale_ck CHECK (
    functional_scale BETWEEN 0 AND 8 AND transaction_scale BETWEEN 0 AND 8
    AND debit = round(debit, functional_scale::int) AND credit = round(credit, functional_scale::int)
    AND transaction_debit = round(transaction_debit, transaction_scale::int)
    AND transaction_credit = round(transaction_credit, transaction_scale::int)),
  CONSTRAINT journal_line_rate_ck CHECK (exchange_rate > 0),
  CONSTRAINT journal_line_quote_ck CHECK (rate_quote_basis IN ('per_unit_of_from', 'per_unit_of_to')),
  CONSTRAINT journal_line_no_ck CHECK (line_no > 0)
) PARTITION BY RANGE (posting_date);
CREATE INDEX journal_line_account_ix ON finance.journal_line (tenant_id, company_id, account_id, posting_date);
SELECT platform.ensure_monthly_date_partitions('finance.journal_line', DATE '2025-01-01', 48);

-- Số dư dạng delta append (không update dòng tổng nóng, ARCH-TXN-04); job gộp theo bucket/watermark ở WP-03.
CREATE TABLE finance.ledger_balance_delta (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  account_id uuid NOT NULL,
  dimension_set_id uuid,
  currency text NOT NULL,
  posting_date date NOT NULL,
  journal_id uuid NOT NULL,
  debit numeric(28, 8) NOT NULL,
  credit numeric(28, 8) NOT NULL,
  created_at timestamptz NOT NULL,
  CONSTRAINT ledger_balance_delta_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ledger_balance_delta_account_fk FOREIGN KEY (tenant_id, company_id, account_id) REFERENCES finance.account (tenant_id, company_id, id),
  CONSTRAINT ledger_balance_delta_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id) REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT ledger_balance_delta_journal_fk FOREIGN KEY (tenant_id, company_id, journal_id) REFERENCES finance.journal (tenant_id, company_id, id),
  CONSTRAINT ledger_balance_delta_amount_ck CHECK (debit >= 0 AND credit >= 0)
);
CREATE INDEX ledger_balance_delta_tb_ix ON finance.ledger_balance_delta (tenant_id, company_id, ledger_id, account_id, posting_date);
CREATE INDEX ledger_balance_delta_journal_ix ON finance.ledger_balance_delta (tenant_id, company_id, journal_id);

-- Uniqueness nguồn posting xuyên partition: một source/version/ledger/purpose → tối đa một journal (FIN-04).
CREATE TABLE finance.posting_source_registry (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  source_type text NOT NULL,
  source_id uuid NOT NULL,
  source_version bigint NOT NULL,
  ledger_id uuid NOT NULL,
  posting_purpose text NOT NULL,
  journal_id uuid NOT NULL,
  posting_date date NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT posting_source_registry_pk PRIMARY KEY (tenant_id, company_id, source_type, source_id, source_version, ledger_id, posting_purpose),
  CONSTRAINT posting_source_registry_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id)
);
CREATE INDEX posting_source_registry_journal_ix ON finance.posting_source_registry (tenant_id, company_id, journal_id);

-- Guard header: chặn INSERT posted, DELETE, sửa khóa/ledger/ngày, sửa bản posted; chỉ owner (qua post_journal) được chuyển posted.
CREATE FUNCTION finance.guard_journal() RETURNS trigger
LANGUAGE plpgsql
SET search_path = finance, pg_catalog
AS $$
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF NEW.state = 'posted' THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'finance.journal.direct_posted_insert';
    END IF;
    IF NOT EXISTS (
      SELECT 1 FROM finance.fiscal_period p
      WHERE p.tenant_id = NEW.tenant_id AND p.company_id = NEW.company_id AND p.id = NEW.fiscal_period_id
        AND p.ledger_id = NEW.ledger_id AND NEW.posting_date BETWEEN p.start_date AND p.end_date) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'finance.journal.period_mismatch';
    END IF;
    RETURN NEW;
  END IF;
  IF TG_OP = 'DELETE' THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'finance.journal.delete_forbidden';
  END IF;
  IF OLD.state = 'posted' THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'finance.journal.posted_immutable';
  END IF;
  IF (NEW.tenant_id, NEW.company_id, NEW.id, NEW.ledger_id, NEW.posting_date, NEW.fiscal_period_id)
     IS DISTINCT FROM (OLD.tenant_id, OLD.company_id, OLD.id, OLD.ledger_id, OLD.posting_date, OLD.fiscal_period_id) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'finance.journal.key_immutable';
  END IF;
  IF NEW.state = 'posted' THEN
    IF OLD.state <> 'approved'
       OR current_user <> (SELECT pg_get_userbyid(c.relowner) FROM pg_class c WHERE c.oid = TG_RELID) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'finance.journal.post_requires_engine';
    END IF;
  END IF;
  RETURN NEW;
END
$$;
CREATE TRIGGER journal_guard BEFORE INSERT OR UPDATE OR DELETE ON finance.journal
  FOR EACH ROW EXECUTE FUNCTION finance.guard_journal();

-- Guard line: khóa parent (cả hai parent nếu chuyển line, theo khóa tăng dần) và từ chối khi parent posted.
-- SECURITY DEFINER, search_path cố định; owner NOBYPASSRLS + FORCE RLS nên vẫn bị policy company giới hạn.
CREATE FUNCTION finance.guard_journal_line() RETURNS trigger
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = finance, pg_catalog
AS $$
DECLARE
  r record;
BEGIN
  FOR r IN
    SELECT j.state FROM finance.journal j
    WHERE (TG_OP <> 'INSERT' AND (j.tenant_id, j.company_id, j.id) = (OLD.tenant_id, OLD.company_id, OLD.journal_id))
       OR (TG_OP <> 'DELETE' AND (j.tenant_id, j.company_id, j.id) = (NEW.tenant_id, NEW.company_id, NEW.journal_id))
    ORDER BY j.tenant_id, j.company_id, j.id
    FOR UPDATE
  LOOP
    IF r.state = 'posted' THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'finance.journal.posted_immutable';
    END IF;
  END LOOP;
  RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END
$$;
CREATE TRIGGER journal_line_guard BEFORE INSERT OR UPDATE OR DELETE ON finance.journal_line
  FOR EACH ROW EXECUTE FUNCTION finance.guard_journal_line();

-- Kiểm một lần cho journal lúc commit: ≥2 dòng, Σ Nợ = Σ Có (functional), đơn tiền tệ cân nguyên tệ,
-- có source registry và balance delta khớp tổng dòng.
CREATE FUNCTION finance.check_journal_balanced() RETURNS trigger
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = finance, pg_catalog
AS $$
DECLARE
  v_count bigint;
  v_debit numeric;
  v_credit numeric;
  v_currencies bigint;
  v_txn_debit numeric;
  v_txn_credit numeric;
  v_delta_debit numeric;
  v_delta_credit numeric;
BEGIN
  SELECT count(*), coalesce(sum(debit), 0), coalesce(sum(credit), 0), count(DISTINCT transaction_currency),
         coalesce(sum(transaction_debit), 0), coalesce(sum(transaction_credit), 0)
    INTO v_count, v_debit, v_credit, v_currencies, v_txn_debit, v_txn_credit
  FROM finance.journal_line
  WHERE tenant_id = NEW.tenant_id AND company_id = NEW.company_id AND posting_date = NEW.posting_date AND journal_id = NEW.id;

  IF v_count < 2 OR v_debit <> v_credit OR v_debit = 0 THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'finance.journal.unbalanced';
  END IF;
  IF v_currencies = 1 AND v_txn_debit <> v_txn_credit THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'finance.journal.unbalanced_transaction_currency';
  END IF;

  SELECT coalesce(sum(debit), 0), coalesce(sum(credit), 0) INTO v_delta_debit, v_delta_credit
  FROM finance.ledger_balance_delta
  WHERE tenant_id = NEW.tenant_id AND company_id = NEW.company_id AND journal_id = NEW.id;
  IF v_delta_debit <> v_debit OR v_delta_credit <> v_credit THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'finance.posting.balance_delta_mismatch';
  END IF;
  RETURN NULL;
END
$$;
CREATE CONSTRAINT TRIGGER journal_balanced_on_post AFTER UPDATE OF state ON finance.journal
  DEFERRABLE INITIALLY DEFERRED
  FOR EACH ROW WHEN (NEW.state = 'posted' AND OLD.state IS DISTINCT FROM 'posted')
  EXECUTE FUNCTION finance.check_journal_balanced();

-- Seal: đường duy nhất chuyển approved → posted. Khóa kỳ FOR SHARE trước rồi header FOR UPDATE (ARCH-TXN-05).
CREATE FUNCTION finance.post_journal(
  p_tenant_id uuid, p_company_id uuid, p_journal_id uuid, p_document_number text, p_posted_by uuid, p_posted_at timestamptz)
RETURNS bigint
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = finance, platform, pg_catalog
AS $$
DECLARE
  v_period_id uuid;
  v_journal finance.journal%ROWTYPE;
  v_period_state text;
BEGIN
  IF NOT platform.company_visible(p_tenant_id, p_company_id) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERN01', MESSAGE = 'platform.resource.not_found';
  END IF;
  IF p_document_number IS NULL OR length(p_document_number) = 0 THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'finance.journal.document_number_required';
  END IF;

  SELECT fiscal_period_id INTO v_period_id FROM finance.journal
  WHERE tenant_id = p_tenant_id AND company_id = p_company_id AND id = p_journal_id;
  IF NOT FOUND THEN
    RAISE EXCEPTION USING ERRCODE = 'ERN01', MESSAGE = 'platform.resource.not_found';
  END IF;

  SELECT state INTO v_period_state FROM finance.fiscal_period
  WHERE tenant_id = p_tenant_id AND company_id = p_company_id AND id = v_period_id
  FOR SHARE;
  IF v_period_state IS NULL OR v_period_state NOT IN ('open', 'soft_closed') THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'finance.period.closed';
  END IF;

  SELECT * INTO v_journal FROM finance.journal
  WHERE tenant_id = p_tenant_id AND company_id = p_company_id AND id = p_journal_id
  FOR UPDATE;
  IF v_journal.state <> 'approved' THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'finance.journal.invalid_state';
  END IF;
  IF NOT EXISTS (
    SELECT 1 FROM finance.posting_source_registry r
    WHERE r.tenant_id = p_tenant_id AND r.company_id = p_company_id AND r.journal_id = p_journal_id) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'finance.posting.source_missing';
  END IF;

  UPDATE finance.journal
  SET state = 'posted', document_number = p_document_number, posted_by = p_posted_by, posted_at = p_posted_at,
      row_version = row_version + 1, updated_at = p_posted_at
  WHERE tenant_id = p_tenant_id AND company_id = p_company_id AND id = p_journal_id;
  RETURN v_journal.row_version + 1;
END
$$;

-- RLS company cho mọi bảng finance; liệt kê tường minh để harness H1-06 kiểm từng bảng.
ALTER TABLE finance.ledger ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.ledger FORCE ROW LEVEL SECURITY;
CREATE POLICY ledger_company_isolation ON finance.ledger
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.fiscal_period ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.fiscal_period FORCE ROW LEVEL SECURITY;
CREATE POLICY fiscal_period_company_isolation ON finance.fiscal_period
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.account ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.account FORCE ROW LEVEL SECURITY;
CREATE POLICY account_company_isolation ON finance.account
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.dimension_type ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.dimension_type FORCE ROW LEVEL SECURITY;
CREATE POLICY dimension_type_company_isolation ON finance.dimension_type
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.dimension_value ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.dimension_value FORCE ROW LEVEL SECURITY;
CREATE POLICY dimension_value_company_isolation ON finance.dimension_value
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.dimension_set ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.dimension_set FORCE ROW LEVEL SECURITY;
CREATE POLICY dimension_set_company_isolation ON finance.dimension_set
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.dimension_set_member ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.dimension_set_member FORCE ROW LEVEL SECURITY;
CREATE POLICY dimension_set_member_company_isolation ON finance.dimension_set_member
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.account_dimension_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.account_dimension_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY account_dimension_rule_company_isolation ON finance.account_dimension_rule
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.journal ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.journal FORCE ROW LEVEL SECURITY;
CREATE POLICY journal_company_isolation ON finance.journal
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.journal_line ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.journal_line FORCE ROW LEVEL SECURITY;
CREATE POLICY journal_line_company_isolation ON finance.journal_line
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.ledger_balance_delta ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.ledger_balance_delta FORCE ROW LEVEL SECURITY;
CREATE POLICY ledger_balance_delta_company_isolation ON finance.ledger_balance_delta
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.posting_source_registry ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.posting_source_registry FORCE ROW LEVEL SECURITY;
CREATE POLICY posting_source_registry_company_isolation ON finance.posting_source_registry
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

REVOKE ALL ON ALL FUNCTIONS IN SCHEMA finance FROM PUBLIC;
GRANT EXECUTE ON FUNCTION finance.post_journal(uuid, uuid, uuid, text, uuid, timestamptz) TO erp_app;

GRANT SELECT, INSERT, UPDATE ON finance.ledger, finance.fiscal_period, finance.account, finance.dimension_type,
  finance.dimension_value, finance.account_dimension_rule TO erp_app;
GRANT SELECT, INSERT ON finance.dimension_set, finance.dimension_set_member TO erp_app;
-- Journal: không DELETE (draft hủy bằng state); guard chặn UPDATE bản posted. Line DELETE chỉ khi parent chưa posted.
GRANT SELECT, INSERT, UPDATE ON finance.journal TO erp_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON finance.journal_line TO erp_app;
REVOKE DELETE ON finance.journal FROM erp_app;
GRANT SELECT, INSERT ON finance.ledger_balance_delta, finance.posting_source_registry TO erp_app;
GRANT SELECT ON finance.ledger, finance.fiscal_period, finance.account, finance.journal, finance.journal_line,
  finance.ledger_balance_delta, finance.dimension_type, finance.dimension_value TO erp_report;

INSERT INTO identity.permission (key, module, capability_id, description, sensitive) VALUES
  ('fin.journal.view', 'fin', 'FIN-03', 'Xem journal', false),
  ('fin.journal.create', 'fin', 'FIN-03', 'Tạo journal tay (draft)', false),
  ('fin.journal.edit', 'fin', 'FIN-03', 'Sửa journal draft', false),
  ('fin.journal.submit', 'fin', 'FIN-03', 'Gửi duyệt journal', false),
  ('fin.journal.approve', 'fin', 'FIN-03', 'Duyệt/từ chối journal', true),
  ('fin.journal.post', 'fin', 'FIN-03', 'Ghi sổ journal', true),
  ('fin.journal.cancel', 'fin', 'FIN-03', 'Hủy journal chưa post', false),
  ('fin.journal.reverse', 'fin', 'FIN-06', 'Đề xuất đảo journal', true),
  ('fin.journal.correct', 'fin', 'FIN-06', 'Điều chỉnh journal', true),
  ('fin.period.reopen', 'fin', 'FIN-02', 'Mở lại kỳ', true),
  ('fin.period.adjust_in_softclose', 'fin', 'FIN-02', 'Post điều chỉnh trong kỳ soft-close', true),
  ('fin.report.view', 'fin', 'FIN-07', 'Xem báo cáo tài chính', false),
  ('fin.report.export', 'fin', 'FIN-07', 'Xuất báo cáo tài chính', true),
  ('fin.report.drilldown', 'fin', 'FIN-07', 'Drill-down báo cáo', false)
ON CONFLICT (key) DO NOTHING;
