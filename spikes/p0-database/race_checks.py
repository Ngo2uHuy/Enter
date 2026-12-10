"""Additional concurrent parent-lock and rollback checks on run.py's disposable DBs."""
import datetime
import hashlib
import json
import run


def main():
    result = {'scope': 'P0 supplemental races only', 'started_at': datetime.datetime.now(datetime.UTC).isoformat()}
    try:
        for version in (17, 18):
            run.VERSION = str(version)
            run.NAME = f'enter-p0-db-{version}'
            label = run.command(['docker', 'inspect', run.NAME, '--format', '{{index .Config.Labels "enter.purpose"}}']).stdout.strip()
            if label != 'p0-disposable':
                raise RuntimeError('Container is not this disposable spike')
            run.command(['docker', 'start', run.NAME])
            try:
                import time
                for _ in range(40):
                    if run.command(['docker', 'exec', run.NAME, 'pg_isready', '-U', 'postgres'], check=False).returncode == 0:
                        break
                    time.sleep(.1)
                run.case('race_seed', "INSERT INTO journal VALUES(1,1,20,1,'race-append','draft'),(1,1,21,1,'race-seal','draft'); INSERT INTO line VALUES(1,1,20,1,1),(1,1,20,2,-1),(1,1,21,1,1),(1,1,21,2,-1)")
                run.held('INSERT INTO line VALUES(1,1,20,3,0.01); SELECT pg_sleep(2)', 'append_locked', lambda: run.case('seal_waits_for_append_parent_lock', "SET LOCAL lock_timeout='200ms'; SELECT post_journal(1,1,20)", error='lock timeout'))
                run.case('seal_sees_committed_unbalanced_append', 'SELECT post_journal(1,1,20)', error='unbalanced journal')
                run.held('SELECT post_journal(1,1,21); SELECT pg_sleep(2)', 'seal_locked', lambda: run.case('append_waits_for_seal_parent_lock', "SET LOCAL lock_timeout='200ms'; INSERT INTO line VALUES(1,1,21,3,1),(1,1,21,4,-1)", error='lock timeout'))
                run.case('append_rejects_after_concurrent_seal', 'INSERT INTO line VALUES(1,1,21,3,1),(1,1,21,4,-1)', error='posted lines immutable')
                run.case('sealed_lines_unchanged_after_race', 'SELECT count(*),sum(amount) FROM line WHERE journal=21', '2|0.00000000')
                run.case('rollback_claim_committed', "SELECT claim('rollback','h','owner')", 'owner')
                run.case('business_completion_rollback', "SELECT complete('rollback','h','owner','rollback-effect'); SELECT 1/0", error='division by zero')
                run.case('rollback_effect_absent', "SELECT count(*) FROM effect WHERE source='rollback-effect'", '0')
                run.case('rollback_claim_still_durable', "SELECT state FROM idem WHERE key='rollback'", 'in_progress')
                run.case('rollback_same_owner_retry', "SELECT complete('rollback','h','owner','rollback-effect')", 'rollback-effect')
                run.case('consumer_rollback_seed', "SELECT emit('consumer-rollback')", '1')
                run.case('consumer_transaction_rollback', "SELECT consume('consumer-rollback',1); SELECT 1/0", error='division by zero')
                run.case('consumer_no_checkpoint_or_inbox_after_rollback', "SELECT (SELECT count(*) FROM checkpoint WHERE stream='consumer-rollback'),(SELECT count(*) FROM inbox WHERE stream='consumer-rollback')", '0|0')
                run.case('consumer_rollback_retry_apply', "SELECT consume('consumer-rollback',1)", 'applied')
            finally:
                run.command(['docker', 'stop', run.NAME])
        result['status'] = 'passed_reduced_spike'
    except Exception as exc:
        result['status'] = 'failed'
        result['failure'] = str(exc)
        raise
    finally:
        result['finished_at'] = datetime.datetime.now(datetime.UTC).isoformat()
        result['source_sha256'] = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in (run.ROOT/'run.py', run.ROOT/'schema.sql', run.ROOT/'race_checks.py')}
        result['checks'] = run.RESULTS
        result['passed'] = sum(c['passed'] for c in run.RESULTS)
        result['failed'] = sum(not c['passed'] for c in run.RESULTS)
        (run.EVIDENCE/'race-evidence.json').write_text(json.dumps(result, indent=2), encoding='utf-8')


if __name__ == '__main__':
    main()
