-- Disposable P0 architectural model; never an ERP migration.
CREATE ROLE p0_owner NOLOGIN NOSUPERUSER NOBYPASSRLS;
CREATE ROLE p0_app NOLOGIN NOSUPERUSER NOBYPASSRLS;
CREATE SCHEMA p0 AUTHORIZATION p0_owner;
SET ROLE p0_owner;
SET search_path=p0,pg_catalog;
CREATE FUNCTION scoped(t int,c int) RETURNS boolean LANGUAGE sql STABLE AS $$
 SELECT t=nullif(current_setting('erp.tenant',true),'')::int
 AND c=ANY(string_to_array(nullif(current_setting('erp.companies',true),''),',')::int[])
$$;
CREATE TABLE period(tenant int,company int,id int,closed boolean NOT NULL DEFAULT false,PRIMARY KEY(tenant,company,id));
CREATE TABLE journal(tenant int,company int,id int,period int,source text NOT NULL,state text NOT NULL DEFAULT 'draft' CHECK(state IN('draft','posted')),
 PRIMARY KEY(tenant,company,id),UNIQUE(tenant,company,source),FOREIGN KEY(tenant,company,period) REFERENCES period);
CREATE TABLE line(tenant int,company int,journal int,id int,amount numeric(28,8) NOT NULL CHECK(amount<>0),PRIMARY KEY(tenant,company,journal,id),FOREIGN KEY(tenant,company,journal) REFERENCES journal);
CREATE FUNCTION guard_journal() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
 IF TG_OP='INSERT' THEN
  IF NEW.state='posted' THEN RAISE EXCEPTION 'direct posted insert forbidden'; END IF;
 ELSIF OLD.state='posted' THEN RAISE EXCEPTION 'posted journal immutable';
 END IF;
 RETURN CASE WHEN TG_OP='DELETE' THEN OLD ELSE NEW END;
END $$;
CREATE TRIGGER journal_immutable BEFORE INSERT OR UPDATE OR DELETE ON journal FOR EACH ROW EXECUTE FUNCTION guard_journal();
CREATE FUNCTION guard_line() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
DECLARE r record;
BEGIN
 -- Both parents are locked in scoped key order on reparenting.
 FOR r IN SELECT * FROM journal j WHERE
  (TG_OP<>'INSERT' AND (j.tenant,j.company,j.id)=(OLD.tenant,OLD.company,OLD.journal)) OR
  (TG_OP<>'DELETE' AND (j.tenant,j.company,j.id)=(NEW.tenant,NEW.company,NEW.journal))
  ORDER BY tenant,company,id FOR UPDATE
 LOOP
  IF r.state='posted' THEN RAISE EXCEPTION 'posted lines immutable'; END IF;
 END LOOP;
 RETURN CASE WHEN TG_OP='DELETE' THEN OLD ELSE NEW END;
END $$;
CREATE TRIGGER line_immutable BEFORE INSERT OR UPDATE OR DELETE ON line FOR EACH ROW EXECUTE FUNCTION guard_line();
CREATE FUNCTION balanced() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
 IF NEW.state='posted' AND (SELECT count(*)<2 OR coalesce(sum(amount),1)<>0 FROM line WHERE (tenant,company,journal)=(NEW.tenant,NEW.company,NEW.id)) THEN
  RAISE EXCEPTION 'unbalanced journal';
 END IF;
 RETURN NULL;
END $$;
CREATE CONSTRAINT TRIGGER journal_balanced AFTER UPDATE ON journal DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION balanced();
CREATE FUNCTION post_journal(t int,c int,jid int) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
DECLARE p int; is_closed boolean;
BEGIN
 SELECT period INTO STRICT p FROM journal WHERE (tenant,company,id)=(t,c,jid);
 SELECT closed INTO STRICT is_closed FROM period WHERE (tenant,company,id)=(t,c,p) FOR SHARE;
 IF is_closed THEN RAISE EXCEPTION 'period closed'; END IF;
 PERFORM 1 FROM journal WHERE (tenant,company,id)=(t,c,jid) FOR UPDATE;
 UPDATE journal SET state='posted' WHERE (tenant,company,id)=(t,c,jid);
END $$;
CREATE FUNCTION close_period(t int,c int,p int) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
BEGIN
 UPDATE period SET closed=true WHERE (tenant,company,id)=(t,c,p);
 IF NOT FOUND THEN RAISE EXCEPTION 'period inaccessible'; END IF;
END $$;
CREATE TABLE idem(tenant int,company int,principal text,operation text,key text,hash text NOT NULL,token text NOT NULL,lease timestamptz NOT NULL,state text NOT NULL CHECK(state IN('in_progress','completed','failed')),result text,PRIMARY KEY(tenant,company,principal,operation,key));
CREATE FUNCTION claim(k text,h text,tok text,seconds numeric DEFAULT 30) RETURNS text LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog SET lock_timeout='250ms' AS $$
DECLARE r idem; t int:=current_setting('erp.tenant')::int; c int:=current_setting('erp.companies')::int;
BEGIN
 INSERT INTO idem VALUES(t,c,'actor','post',k,h,tok,clock_timestamp()+seconds*interval '1 second','in_progress',NULL) ON CONFLICT DO NOTHING;
 SELECT * INTO STRICT r FROM idem WHERE (tenant,company,principal,operation,key)=(t,c,'actor','post',k) FOR UPDATE NOWAIT;
 IF r.hash<>h THEN RAISE EXCEPTION 'request hash conflict'; END IF;
 IF r.state<>'in_progress' THEN RETURN r.state||':'||r.result; END IF;
 IF r.token=tok THEN RETURN tok; END IF;
 IF r.lease>clock_timestamp() THEN RAISE EXCEPTION 'claim busy'; END IF;
 UPDATE idem SET token=tok,lease=clock_timestamp()+seconds*interval '1 second' WHERE (tenant,company,principal,operation,key)=(t,c,'actor','post',k);
 RETURN tok;
END $$;
CREATE TABLE effect(tenant int,company int,source text,PRIMARY KEY(tenant,company,source));
CREATE FUNCTION complete(k text,h text,tok text,src text,delay numeric DEFAULT 0) RETURNS text LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
DECLARE r idem; t int:=current_setting('erp.tenant')::int; c int:=current_setting('erp.companies')::int;
BEGIN
 SELECT * INTO STRICT r FROM idem WHERE (tenant,company,principal,operation,key)=(t,c,'actor','post',k) FOR UPDATE;
 IF r.hash<>h OR r.token<>tok OR r.state<>'in_progress' OR r.lease<=clock_timestamp() THEN RAISE EXCEPTION 'stale owner'; END IF;
 PERFORM pg_sleep(delay);
 INSERT INTO effect VALUES(t,c,src);
 UPDATE idem SET state='completed',result=src WHERE (tenant,company,principal,operation,key)=(t,c,'actor','post',k) AND token=tok;
 RETURN src;
END $$;
CREATE TABLE stream(tenant int,company int,id text,produced int NOT NULL DEFAULT 0,confirmed int NOT NULL DEFAULT 0,token text,lease timestamptz,PRIMARY KEY(tenant,company,id));
CREATE TABLE outbox(tenant int,company int,stream text,seq int,created_at timestamptz NOT NULL DEFAULT now(),acked boolean NOT NULL DEFAULT false,PRIMARY KEY(tenant,company,stream,seq),FOREIGN KEY(tenant,company,stream) REFERENCES stream);
CREATE TABLE checkpoint(tenant int,company int,stream text,seq int NOT NULL DEFAULT 0,PRIMARY KEY(tenant,company,stream),FOREIGN KEY(tenant,company,stream) REFERENCES stream);
CREATE TABLE inbox(tenant int,company int,stream text,seq int,PRIMARY KEY(tenant,company,stream,seq),FOREIGN KEY(tenant,company,stream,seq) REFERENCES outbox);
CREATE FUNCTION emit(s text,stamp timestamptz DEFAULT now()) RETURNS int LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
DECLARE n int; t int:=current_setting('erp.tenant')::int; c int:=current_setting('erp.companies')::int;
BEGIN
 INSERT INTO stream(tenant,company,id) VALUES(t,c,s) ON CONFLICT DO NOTHING;
 UPDATE stream SET produced=produced+1 WHERE (tenant,company,id)=(t,c,s) RETURNING produced INTO STRICT n;
 INSERT INTO outbox VALUES(t,c,s,n,stamp,false);
 RETURN n;
END $$;
CREATE FUNCTION dispatch(s text,tok text,seconds numeric DEFAULT 30) RETURNS int LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
DECLARE r stream; t int:=current_setting('erp.tenant')::int; c int:=current_setting('erp.companies')::int;
BEGIN
 SELECT * INTO r FROM stream WHERE (tenant,company,id)=(t,c,s) AND (lease IS NULL OR lease<clock_timestamp()) FOR UPDATE SKIP LOCKED;
 IF NOT FOUND THEN RETURN NULL; END IF;
 IF NOT EXISTS(SELECT 1 FROM outbox WHERE (tenant,company,stream,seq)=(t,c,s,r.confirmed+1) AND NOT acked) THEN RETURN NULL; END IF;
 UPDATE stream SET token=tok,lease=clock_timestamp()+seconds*interval '1 second' WHERE (tenant,company,id)=(t,c,s);
 RETURN r.confirmed+1;
END $$;
CREATE FUNCTION ack(s text,n int,tok text) RETURNS void LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
DECLARE t int:=current_setting('erp.tenant')::int; c int:=current_setting('erp.companies')::int;
BEGIN
 UPDATE stream SET confirmed=n,lease=NULL WHERE (tenant,company,id)=(t,c,s) AND token=tok AND lease>clock_timestamp() AND confirmed=n-1;
 IF NOT FOUND THEN RAISE EXCEPTION 'stale or non-head ack'; END IF;
 UPDATE outbox SET acked=true WHERE (tenant,company,stream,seq)=(t,c,s,n);
END $$;
CREATE FUNCTION consume(s text,n int) RETURNS text LANGUAGE plpgsql SECURITY DEFINER SET search_path=p0,pg_catalog AS $$
DECLARE last_seq int; t int:=current_setting('erp.tenant')::int; c int:=current_setting('erp.companies')::int;
BEGIN
 INSERT INTO checkpoint VALUES(t,c,s,0) ON CONFLICT DO NOTHING;
 SELECT seq INTO STRICT last_seq FROM checkpoint WHERE (tenant,company,stream)=(t,c,s) FOR UPDATE;
 IF EXISTS(SELECT 1 FROM inbox WHERE (tenant,company,stream,seq)=(t,c,s,n)) THEN RETURN 'duplicate'; END IF;
 IF n<>last_seq+1 THEN RAISE EXCEPTION 'consumer gap'; END IF;
 INSERT INTO inbox VALUES(t,c,s,n);
 UPDATE checkpoint SET seq=n WHERE (tenant,company,stream)=(t,c,s);
 RETURN 'applied';
END $$;
-- A time-partitioned immutable-fact shape; PG requires partition key in UNIQUE/PK.
CREATE TABLE fact(tenant int,company int,journal int,bucket date,id int,PRIMARY KEY(tenant,company,bucket,id),FOREIGN KEY(tenant,company,journal) REFERENCES journal) PARTITION BY RANGE(bucket);
CREATE TABLE fact_2026 PARTITION OF fact FOR VALUES FROM('2026-01-01') TO('2027-01-01');
DO $$ DECLARE n text; BEGIN
 FOREACH n IN ARRAY ARRAY['period','journal','line','idem','effect','stream','outbox','checkpoint','inbox','fact'] LOOP
  EXECUTE format('ALTER TABLE p0.%I ENABLE ROW LEVEL SECURITY',n);
  EXECUTE format('ALTER TABLE p0.%I FORCE ROW LEVEL SECURITY',n);
  EXECUTE format('CREATE POLICY scope ON p0.%I USING(p0.scoped(tenant,company)) WITH CHECK(p0.scoped(tenant,company))',n);
 END LOOP;
END $$;
REVOKE ALL ON ALL FUNCTIONS IN SCHEMA p0 FROM PUBLIC;
GRANT USAGE ON SCHEMA p0 TO p0_app;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA p0 TO p0_app;
GRANT SELECT ON period,journal,line,idem,effect,stream,outbox,checkpoint,inbox,fact TO p0_app;
GRANT INSERT ON period,journal,line,fact TO p0_app;
REVOKE ALL ON fact_2026 FROM p0_app;
RESET ROLE;
