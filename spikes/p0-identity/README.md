# P0 OIDC context spike

Throwaway theo BLUEPRINT SEQ-01(i), DECISIONS §9.2, ARCH §3; IAM-01/03/05, FND-05, REQ-ORG-03. Không chứa product implementation và không thay verification release.

Chạy từ repo `node spikes/p0-identity/run.mjs` sau `docker pull quay.io/keycloak/keycloak:26.4.7`. Script dùng digest `sha256:9409c59bdfb65dbffa20b11e6f18b8abb9281d480c7ca402f51ed3d5977e6007`, local loopback4311, memory768MiB/CPU1. Docker daemon phải chạy. Realm/client-secret tạo ngẫu nhiên ở thư mục temp, không log; finally dừng/xóa đúng container do run tạo và xóa temp. Không xóa container trùng tên của run khác.

Keycloak thật phát token client-credentials, discovery/JWKS thật; verifier Node crypto kiểm RS256/signature/issuer/audience/exp/iat/nbf/subject. JWT cố ý có tenant claim không được ERP cấp; chỉ membership keyed by verified `(issuer,sub)` quyết định selected tenant/company. Replay cache chỉ giữ reference, reauthorize/reproject field dưới grant mới; role/session/membership revoke chặn request. Fixture side effect chỉ counter trong RAM, không tạo journal hoặc tài liệu thật.

Evidence máy đọc trong `evidence/result.json` ghi digest/runtime/memory và từng quan sát thật. Không lưu token/secret/subject. Kết quả chỉ chứng minh pattern thu nhỏ; không khẳng định API, distributed revoke, user login/MFA, PKCE/browser BFF/logout, TLS, external IdP hoặc release tests đã pass. Keycloak26.4.7 là version pin cho experiment, chưa là approved supported/security-scanned baseline sản phẩm tại ngày hiện tại.

Tác động kế toán: không có. Permission fixture chỉ `ap.invoice.view` và `mdm.party.bank.view`; không cấp quyền production. Bank field là chuỗi synthetic. Expiry/iat boundary dùng injected clock và ghi rõ trong output; không giả đã đợi token hết hạn thực.
