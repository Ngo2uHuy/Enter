# P0 — PostgreSQL architectural spike bỏ đi

Đây là model SQL thu nhỏ, **không phải migration/code sản phẩm**, không chứng minh S1/S2 code complete hoặc gate pass. Không import/reference vào product. Phạm vi: REQ-ORG-03/04, REQ-BIZ-01/04/11, IAM-03/05, FIN-03/04, INT-04/OPS-05; evidence kỹ thuật cho ADR-002/003/004/006/007/016 theo ngoại lệ SEQ-01 và DECISIONS §9. Chỉ dữ liệu synthetic tenant 1/2, company 1/2. Không thay posting matrix, account mapping, quyền nghiệp vụ hay statutory binding.

## Chạy lại

Cần Python 3, Docker Linux Engine, quyền pull hai image PostgreSQL. Không cài package/app dependency. Chạy từ repo:

```powershell
python spikes/p0-database/run.py
python spikes/p0-database/race_checks.py
```

Runner chạy PG17 rồi PG18 tuần tự, memory cap 1 GiB/container, 1 CPU, network `none`, không publish port; dùng `docker exec psql`. `trust` chỉ áp dụng database synthetic trong container network-disabled này, không phải cấu hình production. Image digest/server version thật ghi ở evidence; tag chỉ dùng để resolve digest lúc pull. Để tái lập đúng binary cũ, dùng các digest trong `evidence/pg17.json` và `pg18.json` thay tag tại `image` trong runner trên một bản copy của spike.

Runner từ chối nếu tên `enter-p0-db-17` hoặc `enter-p0-db-18` đã tồn tại; không reset/drop database có sẵn. Sau chạy container dừng, volume được giữ. Trước lần mới có thể **đổi tên riêng container spike đã kiểm label** rồi chạy lại; sao lưu evidence trước vì runner ghi các file tên cố định. Không cần xóa volume. `race_checks.py` chạy một lần sau `run.py`, đòi container đúng label, seed key cố định và dừng container ở cuối. Không dùng script này cho database khác.

## Bằng chứng đã chạy

- `evidence/evidence.json`: 142 checks pass/0 fail trên PG17.12 và PG18.7, gồm setup, happy/negative/concurrency cases và hai lần pg_dump/restore. Mỗi DB có 39 rows trước supplemental race; chỉ kiểm chứng pattern nhỏ.
- `evidence/pg17.json`, `pg18.json`: digest, version, memory cap, volume, kích thước DB/data volume, trạng thái stopped. Data volume ~44 MiB và ~61 MiB; nằm dưới budget 6 GiB, không phải benchmark.
- `evidence/checks.jsonl`: stdout/stderr/exit code từng case SQL, bao gồm lỗi bị từ chối đúng mong đợi. Error expected không bị đổi thành success giả: case phải có exit code khác 0 và đúng diagnostic.
- `evidence/race-evidence.json`: 30 checks pass/0 fail cho supplemental concurrent append/seal, rollback business effect/idempotency và consumer checkpoint/inbox trên PG17/18. Chạy sau snapshot restore; dữ liệu container lúc này có thêm fixtures race, nên count/hash cũ là snapshot tại thời điểm backup.
- `evidence/failed-attempt-1/`: lần đầu thật sự thất bại do line guard chạy bằng runtime role không có UPDATE privilege để `FOR UPDATE` parent. Đã sửa guard thành SECURITY DEFINER fixed `search_path`, owner NOBYPASSRLS + FORCE RLS; không nới UPDATE của runtime. Container lỗi được giữ tên `enter-p0-db-17-failed-1`; volume không xóa.

## Ý nghĩa và giới hạn

RLS chứng minh missing context fail-closed, tenant/company SELECT/INSERT, FORCE đối với owner, commit/rollback reset và switch context trên **cùng physical psql session**. Đây là transaction-context reuse proof; **chưa chạy actual Npgsql/EF Core/PgBouncer pooling**. GUC context vẫn phải lấy từ server authorization đáng tin cậy; DB role không phải credential cho người dùng cuối. Quyền action/field/SoD/replay reauthorization thuộc implementation + verification release.

Journal dùng signed `numeric(28,8)` cho một ledger/functional currency, parent row locks, deferred header balance trigger, immutable posted guard cả INSERT cặp cân bằng, revoked direct runtime UPDATE/DELETE, open-period shared lock vs close exclusive lock. Có decimal exact sum/overflow/rounding SQL; **chưa chứng minh .NET intermediate arithmetic, currency minor-unit validation, account/dimension/multicurrency, numbering, ORM/import path**.

Idempotency chứng minh claim commit riêng, hash conflict cả terminal, bounded unique wait, owner lease reclaim, stale owner fence, lock giữ qua lease expiry, effect/result atomic và business uniqueness độc lập key. Principal/operation cố định để model nhỏ; failed-terminal cleanup, TTL, HTTP 409/422 mapping, auth replay, unknown network commit outcome vẫn thuộc product verification.

Outbox chứng minh late commit có timestamp cũ vẫn được pending scan phát hiện, rollback nguyên tử, sequence dưới stream lock, claim stream `SKIP LOCKED`, head-only ACK, stale-token fencing, consumer gap/dedup/checkpoint transaction. Không có broker/provider thật; không chứng minh exactly-once, partition cleanup/retention fencing hoặc side effect ngoài DB.

Partition chứng minh PK chứa partition key, duplicate reject, composite tenant/company FK, parent RLS và runtime không đọc trực tiếp child. `fact` chỉ là shape đại diện; chưa là full journal-line partition migration, registry/ledger/date FK hoặc pruning benchmark. `pg_dump/restore` so khớp count + content MD5 mọi table, không thay WAL/PITR, HA/multi-AZ/DR/key recovery production.
