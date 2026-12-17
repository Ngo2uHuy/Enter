-- capability: AP-01, AP-02, AP-03, PUR-05
-- adr: ADR-003, ADR-004, ADR-013
-- Historical matches lack source snapshots and must be matched again; no inferred approval backfill.
ALTER TABLE payables.supplier_invoice ADD COLUMN lines_sealed boolean NOT NULL DEFAULT true;
CREATE TABLE payables.supplier_invoice_line (
    tenant_id uuid NOT NULL, company_id uuid NOT NULL, invoice_id uuid NOT NULL, id uuid NOT NULL,
    line_no integer NOT NULL, description text NOT NULL, quantity numeric(28,8) NOT NULL,
    net_amount numeric(28,8) NOT NULL, tax_amount numeric(28,8) NOT NULL,
    po_id uuid, po_line_id uuid, receipt_id uuid,
    CONSTRAINT ap_line_pk PRIMARY KEY (tenant_id, company_id, invoice_id, id),
    CONSTRAINT ap_line_no_uq UNIQUE (tenant_id, company_id, invoice_id, line_no),
    CONSTRAINT ap_line_invoice_fk FOREIGN KEY (tenant_id, company_id, invoice_id) REFERENCES payables.supplier_invoice (tenant_id, company_id, id),
    CONSTRAINT ap_line_po_fk FOREIGN KEY (tenant_id, company_id, po_id) REFERENCES purchasing.purchase_order (tenant_id, company_id, id),
    CONSTRAINT ap_line_po_line_fk FOREIGN KEY (tenant_id, company_id, po_id, po_line_id) REFERENCES purchasing.purchase_order_line (tenant_id, company_id, po_id, id),
    CONSTRAINT ap_line_receipt_fk FOREIGN KEY (tenant_id, company_id, receipt_id) REFERENCES purchasing.goods_receipt (tenant_id, company_id, id),
    CONSTRAINT ap_line_values_ck CHECK (line_no BETWEEN 1 AND 100 AND length(description) BETWEEN 1 AND 300 AND quantity > 0 AND net_amount >= 0 AND tax_amount >= 0 AND (po_id IS NOT NULL OR (po_line_id IS NULL AND receipt_id IS NULL)))
);
ALTER TABLE payables.supplier_invoice_line ENABLE ROW LEVEL SECURITY;
ALTER TABLE payables.supplier_invoice_line FORCE ROW LEVEL SECURITY;
CREATE POLICY ap_line_company_iso ON payables.supplier_invoice_line USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
GRANT SELECT, INSERT ON payables.supplier_invoice_line TO erp_app;
GRANT SELECT ON payables.supplier_invoice_line TO erp_report;

ALTER TABLE purchasing.invoice_match ADD COLUMN invoice_line_id uuid, ADD COLUMN po_revision bigint,
    ADD COLUMN receipt_version bigint, ADD COLUMN is_current boolean NOT NULL DEFAULT false,
    ADD CONSTRAINT pur_match_ap_line_fk FOREIGN KEY (tenant_id, company_id, supplier_invoice_id, invoice_line_id)
        REFERENCES payables.supplier_invoice_line (tenant_id, company_id, invoice_id, id);
CREATE UNIQUE INDEX pur_match_current_line_uq ON purchasing.invoice_match (tenant_id, company_id, supplier_invoice_id, invoice_line_id) NULLS NOT DISTINCT WHERE is_current;
CREATE INDEX ap_line_source_ix ON payables.supplier_invoice_line (tenant_id, company_id, po_id, receipt_id);

CREATE FUNCTION payables.lock_invoice_match_sources(t uuid, c uuid, i uuid) RETURNS void LANGUAGE plpgsql AS $$
BEGIN
    PERFORM p.id FROM purchasing.purchase_order p WHERE p.tenant_id = t AND p.company_id = c AND p.id IN (
        SELECT po_id FROM payables.supplier_invoice_line WHERE tenant_id = t AND company_id = c AND invoice_id = i
        UNION SELECT po_id FROM purchasing.invoice_match WHERE tenant_id = t AND company_id = c AND supplier_invoice_id = i AND is_current
    ) ORDER BY p.id FOR UPDATE;
    PERFORM r.id FROM purchasing.goods_receipt r WHERE r.tenant_id = t AND r.company_id = c AND r.id IN (
        SELECT receipt_id FROM payables.supplier_invoice_line WHERE tenant_id = t AND company_id = c AND invoice_id = i
        UNION SELECT receipt_id FROM purchasing.invoice_match WHERE tenant_id = t AND company_id = c AND supplier_invoice_id = i AND is_current
    ) ORDER BY r.id FOR UPDATE;
END $$;

CREATE FUNCTION payables.invoice_match_ready(t uuid, c uuid, i uuid) RETURNS boolean LANGUAGE sql STABLE AS $$
    SELECT EXISTS (
        SELECT 1 FROM payables.supplier_invoice a WHERE a.tenant_id = t AND a.company_id = c AND a.id = i
        AND EXISTS (SELECT 1 FROM purchasing.invoice_match m WHERE m.tenant_id = t AND m.company_id = c AND m.supplier_invoice_id = i AND m.is_current)
        AND NOT EXISTS (
            SELECT 1 FROM payables.supplier_invoice_line l WHERE l.tenant_id = t AND l.company_id = c AND l.invoice_id = i
            AND NOT EXISTS (SELECT 1 FROM purchasing.invoice_match m WHERE m.tenant_id = t AND m.company_id = c AND m.supplier_invoice_id = i AND m.invoice_line_id = l.id AND m.is_current)
        )
        AND NOT EXISTS (
            SELECT 1 FROM purchasing.invoice_match m
            LEFT JOIN purchasing.purchase_order p ON p.tenant_id = t AND p.company_id = c AND p.id = m.po_id
            LEFT JOIN purchasing.goods_receipt r ON r.tenant_id = t AND r.company_id = c AND r.id = m.receipt_id
            LEFT JOIN payables.supplier_invoice_line l ON l.tenant_id = t AND l.company_id = c AND l.invoice_id = i AND l.id = m.invoice_line_id
            WHERE m.tenant_id = t AND m.company_id = c AND m.supplier_invoice_id = i AND m.is_current
            AND (m.status NOT IN ('matched', 'exception_approved') OR p.id IS NULL OR p.approved_by IS NULL
                OR p.status NOT IN ('approved', 'partially_received', 'received') OR m.po_revision IS DISTINCT FROM p.revision_no
                OR p.supplier_party_id <> a.party_id OR p.currency_code <> a.currency_code
                OR (m.status = 'exception_approved' AND (m.approved_by IS NULL OR m.approved_by = a.created_by OR m.approved_by = m.matched_by))
                OR (m.invoice_line_id IS NOT NULL AND (l.id IS NULL OR l.po_id IS DISTINCT FROM m.po_id OR l.po_line_id IS DISTINCT FROM m.po_line_id
                    OR l.receipt_id IS DISTINCT FROM m.receipt_id OR l.quantity <> m.invoice_qty OR l.net_amount <> m.invoice_amount))
                OR (m.invoice_line_id IS NULL AND (m.invoice_amount <> a.subtotal_amount OR EXISTS (SELECT 1 FROM payables.supplier_invoice_line x WHERE x.tenant_id = t AND x.company_id = c AND x.invoice_id = i)))
                OR (m.match_mode = 'three_way' AND (r.id IS NULL OR r.status <> 'posted' OR r.po_id <> p.id OR r.po_line_id IS DISTINCT FROM m.po_line_id OR r.row_version IS DISTINCT FROM m.receipt_version))
                OR (m.match_mode = 'two_way' AND m.receipt_id IS NOT NULL)
                OR (SELECT coalesce(sum(x.invoice_qty),0) FROM purchasing.invoice_match x JOIN payables.supplier_invoice y
                    ON y.tenant_id = x.tenant_id AND y.company_id = x.company_id AND y.id = x.supplier_invoice_id
                    WHERE x.tenant_id = t AND x.company_id = c AND x.po_id = m.po_id AND x.po_line_id IS NOT DISTINCT FROM m.po_line_id
                        AND x.is_current AND y.state <> 'cancelled') > coalesce((SELECT pl.quantity FROM purchasing.purchase_order_line pl WHERE pl.tenant_id=t AND pl.company_id=c AND pl.po_id=p.id AND pl.id=m.po_line_id),p.quantity) * (1+p.tolerance_pct)
                OR (m.receipt_id IS NOT NULL AND (SELECT coalesce(sum(x.invoice_qty),0) FROM purchasing.invoice_match x JOIN payables.supplier_invoice y
                    ON y.tenant_id=x.tenant_id AND y.company_id=x.company_id AND y.id=x.supplier_invoice_id
                    WHERE x.tenant_id=t AND x.company_id=c AND x.receipt_id=m.receipt_id AND x.is_current AND y.state <> 'cancelled') > r.quantity-r.returned_qty)
            )
        )
    )
$$;
REVOKE ALL ON FUNCTION payables.lock_invoice_match_sources(uuid, uuid, uuid), payables.invoice_match_ready(uuid, uuid, uuid) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION payables.lock_invoice_match_sources(uuid, uuid, uuid) TO erp_app;
GRANT EXECUTE ON FUNCTION payables.invoice_match_ready(uuid, uuid, uuid) TO erp_app, erp_report;

CREATE FUNCTION payables.guard_invoice_line() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE a payables.supplier_invoice%ROWTYPE; p purchasing.purchase_order%ROWTYPE; r purchasing.goods_receipt%ROWTYPE; scale integer;
BEGIN
    IF TG_OP <> 'INSERT' THEN RAISE EXCEPTION 'Invoice lines are immutable; cancel and recreate draft'; END IF;
    SELECT * INTO a FROM payables.supplier_invoice WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.invoice_id FOR UPDATE;
    IF NOT FOUND OR a.state <> 'draft' OR a.lines_sealed THEN RAISE EXCEPTION 'Invoice lines sealed'; END IF;
    IF NEW.po_id IS NULL THEN RAISE EXCEPTION 'Explicit lines require a purchase source'; END IF;
    SELECT * INTO p FROM purchasing.purchase_order WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.po_id FOR SHARE;
    IF NOT FOUND OR p.supplier_party_id <> a.party_id OR p.currency_code <> a.currency_code THEN RAISE EXCEPTION 'Invoice source supplier/currency mismatch'; END IF;
    IF NEW.po_line_id IS NULL AND EXISTS (SELECT 1 FROM purchasing.purchase_order_line WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND po_id=NEW.po_id) THEN RAISE EXCEPTION 'Select source PO line'; END IF;
    IF NEW.receipt_id IS NOT NULL THEN
        SELECT * INTO r FROM purchasing.goods_receipt WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.receipt_id FOR SHARE;
        IF NOT FOUND OR r.po_id<>NEW.po_id OR r.po_line_id IS DISTINCT FROM NEW.po_line_id OR r.status<>'posted' THEN RAISE EXCEPTION 'Invoice receipt source mismatch'; END IF;
    END IF;
    SELECT minor_unit INTO scale FROM platform.currency WHERE code=a.currency_code;
    IF NEW.net_amount<>round(NEW.net_amount,scale) OR NEW.tax_amount<>round(NEW.tax_amount,scale) THEN RAISE EXCEPTION 'Invoice amount currency precision'; END IF;
    RETURN NEW;
END $$;
CREATE TRIGGER ap_line_guard BEFORE INSERT OR UPDATE OR DELETE ON payables.supplier_invoice_line FOR EACH ROW EXECUTE FUNCTION payables.guard_invoice_line();
CREATE FUNCTION payables.check_invoice_line_total() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE a payables.supplier_invoice%ROWTYPE; n numeric; v numeric;
BEGIN
    SELECT * INTO a FROM payables.supplier_invoice WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.invoice_id;
    SELECT sum(net_amount),sum(tax_amount) INTO n,v FROM payables.supplier_invoice_line WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND invoice_id=NEW.invoice_id;
    IF n IS DISTINCT FROM a.subtotal_amount OR v IS DISTINCT FROM a.tax_amount THEN RAISE EXCEPTION 'Invoice line/header totals differ'; END IF;
    RETURN NULL;
END $$;
CREATE CONSTRAINT TRIGGER ap_line_total AFTER INSERT ON payables.supplier_invoice_line DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION payables.check_invoice_line_total();

CREATE FUNCTION payables.guard_invoice_post() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'INSERT' AND NEW.state <> 'draft' THEN RAISE EXCEPTION 'Create draft invoice first'; END IF;
    IF TG_OP = 'UPDATE' AND OLD.lines_sealed AND NOT NEW.lines_sealed THEN RAISE EXCEPTION 'Invoice lines cannot be reopened'; END IF;
    IF TG_OP = 'UPDATE' AND (NEW.subtotal_amount<>OLD.subtotal_amount OR NEW.tax_amount<>OLD.tax_amount OR NEW.total_amount<>OLD.total_amount OR NEW.party_id<>OLD.party_id OR NEW.currency_code<>OLD.currency_code OR NEW.exchange_rate<>OLD.exchange_rate OR NEW.ledger_id<>OLD.ledger_id OR NEW.invoice_date<>OLD.invoice_date) THEN RAISE EXCEPTION 'Invoice financial fields immutable; recreate draft'; END IF;
    IF TG_OP = 'UPDATE' AND OLD.state = 'posted' AND (NEW.state <> OLD.state OR NEW.journal_id IS DISTINCT FROM OLD.journal_id OR NEW.subtotal_amount <> OLD.subtotal_amount OR NEW.tax_amount <> OLD.tax_amount OR NEW.party_id <> OLD.party_id OR NEW.ledger_id <> OLD.ledger_id OR NEW.currency_code <> OLD.currency_code) THEN RAISE EXCEPTION 'Posted invoice is immutable'; END IF;
    IF NEW.state = 'posted' AND (TG_OP='INSERT' OR OLD.state <> 'posted') AND (NEW.journal_id IS NULL OR NEW.is_held OR NOT payables.invoice_match_ready(NEW.tenant_id,NEW.company_id,NEW.id)) THEN RAISE EXCEPTION 'Posting requires current match evidence and journal'; END IF;
    RETURN NEW;
END $$;
CREATE TRIGGER ap_invoice_post_guard BEFORE INSERT OR UPDATE ON payables.supplier_invoice FOR EACH ROW EXECUTE FUNCTION payables.guard_invoice_post();

CREATE FUNCTION purchasing.guard_invoice_match_source() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE a payables.supplier_invoice%ROWTYPE; p purchasing.purchase_order%ROWTYPE; r purchasing.goods_receipt%ROWTYPE;
    price numeric; expected numeric; scale integer;
BEGIN
    SELECT * INTO p FROM purchasing.purchase_order WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.po_id FOR UPDATE;
    IF NEW.receipt_id IS NOT NULL THEN
        SELECT * INTO r FROM purchasing.goods_receipt WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.receipt_id FOR UPDATE;
    END IF;
    SELECT * INTO a FROM payables.supplier_invoice WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.supplier_invoice_id FOR UPDATE;
    IF NOT FOUND OR a.state NOT IN ('draft','submitted','approved') OR NOT a.lines_sealed THEN RAISE EXCEPTION 'Only sealed unposted invoices can be matched'; END IF;
    IF TG_OP='UPDATE' AND (NEW.po_id<>OLD.po_id OR NEW.po_line_id IS DISTINCT FROM OLD.po_line_id OR NEW.receipt_id IS DISTINCT FROM OLD.receipt_id OR NEW.invoice_line_id IS DISTINCT FROM OLD.invoice_line_id OR NEW.supplier_invoice_id<>OLD.supplier_invoice_id OR NEW.invoice_qty<>OLD.invoice_qty OR NEW.invoice_amount<>OLD.invoice_amount OR NEW.po_revision IS DISTINCT FROM OLD.po_revision OR NEW.receipt_version IS DISTINCT FROM OLD.receipt_version) THEN RAISE EXCEPTION 'Rematch rather than edit source evidence'; END IF;
    IF NOT NEW.is_current THEN RETURN NEW; END IF;
    IF p.approved_by IS NULL OR p.status NOT IN ('approved','partially_received','received') OR NEW.po_revision IS DISTINCT FROM p.revision_no OR p.supplier_party_id<>a.party_id OR p.currency_code<>a.currency_code THEN RAISE EXCEPTION 'Current approved PO required'; END IF;
    IF NEW.match_mode='three_way' AND (r.id IS NULL OR r.status<>'posted' OR r.po_id<>p.id OR r.po_line_id IS DISTINCT FROM NEW.po_line_id OR NEW.receipt_version IS DISTINCT FROM r.row_version) THEN RAISE EXCEPTION 'Current posted receipt required'; END IF;
    IF NEW.match_mode='two_way' AND NEW.receipt_id IS NOT NULL THEN RAISE EXCEPTION 'Two way match has no receipt'; END IF;
    IF NEW.invoice_qty<=0 OR NEW.invoice_amount<0 THEN RAISE EXCEPTION 'Positive match quantity required'; END IF;
    IF NEW.status='exception_approved' AND (NEW.approved_by IS NULL OR NEW.approved_by=a.created_by OR NEW.approved_by=NEW.matched_by OR nullif(btrim(NEW.exception_reason),'') IS NULL) THEN RAISE EXCEPTION 'Independent exception approval required'; END IF;
    SELECT coalesce(l.unit_price,p.unit_price),c.minor_unit INTO price,scale FROM platform.currency c LEFT JOIN purchasing.purchase_order_line l ON l.tenant_id=NEW.tenant_id AND l.company_id=NEW.company_id AND l.po_id=p.id AND l.id=NEW.po_line_id WHERE c.code=p.currency_code;
    expected:=round(NEW.invoice_qty*price,scale);
    IF NEW.status='matched' AND abs(NEW.invoice_amount-expected)>round(expected*p.tolerance_pct,scale) THEN RAISE EXCEPTION 'Price exception requires independent approval'; END IF;
    RETURN NEW;
END $$;
CREATE TRIGGER pur_invoice_match_source_guard BEFORE INSERT OR UPDATE ON purchasing.invoice_match FOR EACH ROW EXECUTE FUNCTION purchasing.guard_invoice_match_source();

CREATE OR REPLACE FUNCTION purchasing.guard_match_source_line() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE a payables.supplier_invoice%ROWTYPE; l payables.supplier_invoice_line%ROWTYPE;
BEGIN
    SELECT * INTO a FROM payables.supplier_invoice WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND id=NEW.supplier_invoice_id;
    IF NOT FOUND THEN RAISE EXCEPTION 'Invoice source missing'; END IF;
    IF NEW.invoice_line_id IS NOT NULL THEN
        SELECT * INTO l FROM payables.supplier_invoice_line WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND invoice_id=NEW.supplier_invoice_id AND id=NEW.invoice_line_id;
        IF NOT FOUND OR l.po_id IS DISTINCT FROM NEW.po_id OR l.po_line_id IS DISTINCT FROM NEW.po_line_id OR l.receipt_id IS DISTINCT FROM NEW.receipt_id OR l.quantity<>NEW.invoice_qty OR l.net_amount<>NEW.invoice_amount THEN RAISE EXCEPTION 'Invoice allocation source mismatch'; END IF;
    ELSIF a.subtotal_amount<>NEW.invoice_amount OR EXISTS (SELECT 1 FROM payables.supplier_invoice_line WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND invoice_id=NEW.supplier_invoice_id) THEN
        RAISE EXCEPTION 'Select the explicit invoice line';
    END IF;
    IF NEW.po_line_id IS NULL AND EXISTS (SELECT 1 FROM purchasing.purchase_order_line WHERE tenant_id=NEW.tenant_id AND company_id=NEW.company_id AND po_id=NEW.po_id) THEN RAISE EXCEPTION 'Select source PO line'; END IF;
    RETURN NEW;
END $$;
