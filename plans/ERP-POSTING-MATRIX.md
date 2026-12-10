# Posting matrix ERP — tier S, country pack VN

Phiên bản 1.4, ngày 07/12/2026. Dùng cùng [catalog](ERP-FUNCTION-CATALOG.md) (hợp đồng dùng chung, dòng 13), [kiến trúc](ERP-ARCHITECTURE.md) (ARCH-TXN-01/02, ADR-004), [thuật toán](ERP-ALGORITHMS.md) (ALG-03/04/06/15/29/30/31) và [blueprint](ERP-IMPLEMENTATION-BLUEPRINT.md) (skill posting rule: dòng matrix + fixture + ID).

**Trạng thái: baseline thiết kế đã chọn theo ủy quyền người dùng tại [ERP-DECISIONS](ERP-DECISIONS.md) §4.** Mapping/statutory seed chưa có xác nhận chuyên môn không được kích hoạt production; chuyên gia MUST xác minh nguồn/hiệu lực và ký trước phát hành. Quyết định thiết kế của agent không tự là chữ ký pháp lý hay bằng chứng test pass.

## 1. Mục đích, phạm vi, quy ước

| Mục | Nội dung |
|---|---|
| Mục đích | Bút toán kỳ vọng Nợ/Có cho mọi capability tier S có tác động kế toán; làm đầu vào cho posting rule (FIN-04), fixture test và permission theo action |
| Phạm vi | Tier S; country pack VN; chế độ kế toán mặc định TT 99/2025/TT-BTC (năm tài chính bắt đầu từ/sau 01/01/2026); cột cuối ghi khác biệt khi company chọn TT 133/2016/TT-BTC (DNNVV) |
| Không thuộc phạm vi | Tier M+ (payroll run PAY-02/06, standard cost INV-07, multi-book, thuế hoãn lại 8212/243/347, lease, consolidation); kiểm kê định kỳ (TT99 bỏ TK 611/631) |
| TK | Số hiệu theo Phụ lục II TT99. TK trong bảng là **giá trị mặc định của account determination** (key theo company × loại chứng từ × nhóm hàng/item × kho × nhóm đối tượng × tax code × currency), có phiên bản theo ngày hiệu lực; code MUST NOT hardcode số hiệu. DN được tự mở TK cấp 2/3 (Điều 11 TT99) → ghi "(chi tiết)" nghĩa là TK con do company cấu hình |
| Đảo/điều chỉnh | Không sửa/xóa journal posted. Hủy = bút toán đảo (cùng dòng, đổi chiều) có reference + reason (FIN-06); sai lệch giá trị = bút toán điều chỉnh delta. Kỳ đã hard-close → ghi vào kỳ mở theo policy |
| Cân bằng | Σ Nợ = Σ Có tuyệt đối theo functional currency từng company/ledger (ARCH-TXN-02, ALG-15). Mỗi dòng quy đổi rồi round theo minor unit; chênh lệch làm tròn → 1 dòng TK rounding cấu hình (rounding_loss/gain theo Q8 đã chọn, template 811/711; legal binding theo pack) có ngưỡng cảnh báo |
| Idempotency | Một source/version → tối đa một journal hợp lệ (FIN-04); retry trả lại journal cũ |
| Dimension | C = company/ledger; B = chi nhánh; P = đối tượng (KH/NCC/NV); I = item; W = kho/location; CC = bộ phận/cost center; CUR = currency + rate snapshot; TX = tax code/kỳ thuế; AS = mã TSCĐ/CCDC; CT = hợp đồng vay/khế ước; DOC = chứng từ nguồn (mọi dòng, ngầm định) |

## 2. Bảng posting chính

### 2.1 Bán hàng và phải thu (O2C)

| PM-ID | Catalog ID | Sự kiện/chứng từ | Nợ | Có | Số tiền/căn cứ | Dimension bắt buộc | Đảo/điều chỉnh | Ghi chú TT133/pack |
|---|---|---|---|---|---|---|---|---|
| PM-001 | SAL-06, AR-01, TAX-12 | Ghi nhận doanh thu theo hóa đơn bán (HĐĐT đã cấp số) | 131 | 511; 33311 | 511 = base sau chiết khấu dòng (ALG-29); 33311 = VAT theo tax code; 131 = tổng thanh toán | C, B, P, I, CC, TX, CUR | Đảo toàn bộ khi HĐ bị thay thế (PM-008) | TT133 giống. VAT suất theo TAX-01 (giảm 8% theo nghị quyết có thời hạn — cần xác minh) |
| PM-002 | SAL-05, INV-02, INV-06 | Giá vốn khi xuất giao hàng | 632 | 156 (hoặc 155/152) | Giá vốn theo cost book (FIFO/BQ/đích danh) | C, B, I, W, CC | Hàng trả lại → PM-006 | TT133 giống |
| PM-003 | SAL-03, SAL-06 | Chiết khấu thương mại trừ ngay trên hóa đơn | — | — | Không hạch toán riêng: 511 ghi net (base đã trừ CK) | — | — | Cần chuyên gia xác nhận ghi net hay gross+521 |
| PM-004 | AR-03, TAX-04 | Chiết khấu thương mại phát sinh sau (theo doanh số), lập HĐ điều chỉnh giảm | 521 (chi tiết CKTM); 33311 | 131 | Giá trị CK chưa thuế; VAT tương ứng | C, P, I, CC, TX | Đảo nếu HĐ điều chỉnh bị thay thế | TT99 không còn 5211/5212/5213 cấp 2 (Phụ lục II) → mở chi tiết. TT133 không có 521: Nợ 511 trực tiếp |
| PM-005 | AR-03, TAX-04 | Giảm giá hàng bán (HĐ điều chỉnh giảm) | 521 (chi tiết giảm giá); 33311 | 131 | Như PM-004 | C, P, I, TX | — | TT133: Nợ 511 |
| PM-006 | SAL-07, AR-03, INV-02 | Hàng bán bị trả lại — giảm doanh thu/công nợ | 521 (chi tiết hàng trả lại); 33311 | 131 | Đơn giá/VAT theo HĐ gốc × SL trả | C, P, I, TX | — | TT133: Nợ 511. Chứng từ trả hàng (người bán lập HĐ điều chỉnh hay người mua lập HĐ) theo NĐ70/2025 — cần xác minh |
| PM-007 | SAL-07, INV-02 | Hàng trả lại nhập kho | 156 | 632 | Giá vốn của lần xuất gốc (truy lineage ALG-03) | C, I, W | Nếu hàng hỏng: Nợ 1381/Có 632 chờ xử lý | TT133 giống |
| PM-008 | TAX-04, AR-03 | HĐ thay thế (NĐ123 sửa bởi NĐ70/2025, TT32/2025) | (a) đảo PM-001 gốc; (b) PM-001 mới | — | Toàn bộ HĐ gốc / HĐ thay thế | như PM-001 + ref HĐ gốc | Không sửa journal gốc | Kỳ khai VAT của phần chênh lệch theo rule pack — cần xác minh |
| PM-009 | TAX-04, AR-03 | HĐ điều chỉnh tăng/giảm sai sót số tiền | Tăng: 131 / Giảm: 511 (hoặc 521); 33311 | Tăng: 511; 33311 / Giảm: 131 | Delta so với HĐ gốc | như PM-001 + ref HĐ gốc | — | Dùng 511 hay 521 cho giảm do sai sót: chính sách Q5 |
| PM-010 | AR-02, CAS-02 | Thu tiền khách hàng | 111 / 112 | 131 | Số allocate; phần chưa phân bổ vẫn ghi Có 131 theo P (unapplied, dư Có) | C, P, CUR | Đảo khi undo receipt (CAS-05) | TT99 bỏ cấp 2 111x/112x → tiền theo CUR + tài khoản ngân hàng là dimension. TT133 giữ 1111/1112, 1121/1122 |
| PM-011 | AR-02 | Chiết khấu thanh toán cho khách | 635 | 131 | Theo điều khoản thanh toán; không giảm VAT | C, P | — | TT133 giống |
| PM-012 | AR-02, FIN-09 | Thu tiền nợ ngoại tệ — chênh lệch tỷ giá đã thực hiện | 112 (CUR); 635 nếu lỗ | 131 (tỷ giá ghi sổ); 515 nếu lãi | 112 theo tỷ giá thực tế ngày thu; 131 theo tỷ giá ghi sổ (đích danh/BQ di động — Q3) | C, P, CUR (rate snapshot 2 phía) | — | Rule tỷ giá (mua/bán NHTM) — cần xác minh |
| PM-013 | SAL-05 | Xuất hàng gửi bán/giao chưa chuyển quyền kiểm soát | 157 | 156 | Giá vốn | C, I, W, P | Khi ghi nhận DT: Nợ 632/Có 157 | TT133 giống |

### 2.2 Mua hàng và phải trả (P2P)

| PM-ID | Catalog ID | Sự kiện/chứng từ | Nợ | Có | Số tiền/căn cứ | Dimension bắt buộc | Đảo/điều chỉnh | Ghi chú TT133/pack |
|---|---|---|---|---|---|---|---|---|
| PM-020 | PUR-04, AP-01 (owner), PUR-05 (match), INV-02 | Nhập kho có hóa đơn (3-way match) | 156 / 152 / 153; 1331 | 331 | Giá chưa VAT; VAT đủ điều kiện khấu trừ (AP-10) | C, P, I, W, TX, CUR | Đảo khi hủy receipt chưa xuất | TT99 bỏ 1561/1562/1567 → giá mua + chi phí mua đều vào 156 (chi tiết tùy chọn). TT133 vẫn có 1561/1562 nếu company dùng — cần xác minh |
| PM-021 | PUR-04 | Hàng về chưa có hóa đơn (GRNI) | 156 / 152 | 331 (chi tiết "tạm tính chưa HĐ") | Giá PO tạm tính | C, P, I, W | Khi HĐ về: PM-022 | Thay vì TK clearing riêng; Q6 |
| PM-022 | AP-01 (owner), PUR-05 (match) | Hóa đơn về sau GRNI | 331 (tạm tính); 1331; chênh lệch giá: 156 nếu còn tồn / 632 nếu đã xuất | 331 (chính thức); hoặc Có 156/632 nếu giá giảm | Delta giá = HĐ − tạm tính | C, P, I, TX | — | Phân bổ delta còn tồn/đã xuất theo ALG-03/04 |
| PM-023 | AP-01 (owner), PUR-05 (match) | Hóa đơn về, hàng chưa về cuối kỳ | 151; 1331 | 331 | Giá HĐ | C, P, I | Hàng về: Nợ 156/Có 151 | TT133 có 151 |
| PM-024 | AP-01 (owner), PUR-05 (match), INV-06 | Chi phí mua (vận chuyển, bốc xếp) vào giá gốc | 156 / 152 (phân bổ ALG-06); 1331 | 331 / 111 / 112 | Theo tiêu thức phân bổ; phần hàng đã xuất → 632 | C, P, I, W, TX | — | TT99 bỏ 1562; TT133: 1562 nếu dùng |
| PM-025 | AST-02, AP-01 | Mua TSCĐ đưa vào dùng ngay | 211 / 213; 1332 | 331 / 112 | Nguyên giá gồm chi phí trực tiếp | C, P, AS, CC, TX | Đảo nếu hủy | TT99 bỏ cấp 2 2111–2118/2131–2138 (Phụ lục II). TT133: 2111/2113 (không có 213) |
| PM-026 | AST-02 | Mua TSCĐ cần lắp đặt/qua XDCB | 2411 (Mua sắm TSCĐ); 1332 | 331 | Chi phí tích lũy | C, P, AS | Hoàn thành: Nợ 211/Có 2411 | TT99: 2411 Mua sắm, 2412 XDCB, 2413 Sửa chữa, bảo dưỡng định kỳ, 2414 Nâng cấp, cải tạo (mới) |
| PM-027 | PUR-06, AP-04 | Trả lại hàng mua | 331 | 156; 1331 | Giá/VAT theo HĐ mua gốc × SL | C, P, I, W, TX | — | TT133 giống |
| PM-028 | AP-04 | Giảm giá/CKTM được hưởng sau mua | 331 | 156 (còn tồn) / 632 (đã xuất); 1331 | Delta theo HĐ điều chỉnh của NCC | C, P, I, TX | — | — |
| PM-029 | AP-03, CAS-02 | Ứng trước cho NCC | 331 | 112 / 111 | Số ứng (dư Nợ 331 theo P) | C, P, CUR | Apply vào HĐ: bù trừ trong 331, không journal mới nếu cùng TK | — |
| PM-030 | AP-01, CAS-02 | Trả tiền NCC | 331 | 112 / 111 | Số allocate | C, P, CUR | Đảo khi undo payment | Chi tiền mặt ≥ ngưỡng ảnh hưởng khấu trừ VAT (AP-10) |
| PM-031 | AP-01, FIN-09 | Trả nợ ngoại tệ — chênh lệch tỷ giá đã thực hiện | 331 (tỷ giá ghi sổ); 635 nếu lỗ | 112 (tỷ giá ghi sổ tiền); 515 nếu lãi | Như PM-012, chiều ngược | C, P, CUR | — | — |
| PM-032 | AP-01 | Chiết khấu thanh toán được hưởng | 331 | 515 | Theo điều khoản | C, P | — | — |
| PM-033 | AP-10 | VAT đầu vào không đủ điều kiện khấu trừ | 642 / 632 / 156 / 211 (theo đối tượng chịu) | 1331 / 1332 | Số VAT bị loại | C, P, TX, CC | Nếu sau đó đủ điều kiện: bút toán ngược | Ngưỡng thanh toán không dùng tiền mặt theo Luật GTGT hiện hành — cần xác minh |
| PM-034 | TAX-06 | Nhập khẩu: thuế NK, VAT hàng NK | 156 (thuế NK); 1331 | 3333; 33312 | Theo tờ khai hải quan | C, P, I, TX | — | TT99 mới: 1383 Thuế TTĐB hàng NK (chỉ khi được khấu trừ) |

### 2.3 Kho

| PM-ID | Catalog ID | Sự kiện/chứng từ | Nợ | Có | Số tiền/căn cứ | Dimension bắt buộc | Đảo/điều chỉnh | Ghi chú TT133/pack |
|---|---|---|---|---|---|---|---|---|
| PM-040 | INV-02 | Xuất kho dùng nội bộ (vật tư, quản lý) | 642x / 641x / 627x | 152 / 153 / 156 | Giá xuất theo cost book | C, I, W, CC | Nhập lại: ngược | TT133: 6421/6422 (không có 641, 627) |
| PM-041 | INV-03 | Chuyển kho trong company, cùng TK và không đổi financial dimension | — | — | Stock movement hai đầu cùng giá trị; không bắt buộc GL journal | C, I, W nguồn/đích trên stock ledger | Đảo bằng transfer đối ứng theo state | Mặc định BP-05: vị trí vật lý không tự sinh journal. Nếu đổi TK hoặc dimension kế toán cần theo dõi bằng GL: Nợ TK/dimension đích, Có TK/dimension nguồn, theo mapping được KTT duyệt; không đổi tenant/company |
| PM-042 | INV-03 | Chuyển kho có bước in-transit | — nếu không đổi account/financial dimension | — nếu không đổi account/financial dimension | Stock movement nguồn → in-transit → đích theo giá vốn nguồn | C, I, W, B | Đảo transfer theo trạng thái, không xóa posted | Q7: location/state riêng; GL chỉ khi account/dimension kế toán đổi theo PM-041, không mặc định dùng 151 hoặc tạo journal để lưu vị trí |
| PM-043 | INV-13, FIN-19 | Chuyển kho sang chi nhánh hạch toán phụ thuộc có sổ riêng (phiếu XK kiêm VCNB điện tử) | HQ: 1368; CN: 156 | HQ: 156; CN: 3368 | Giá vốn (không ghi DT nội bộ) | C, B (2 phía), I, W | Hủy: ngược hai phía | TT99 cho phép DN tự quyết ghi/không ghi DT nội bộ (tài liệu BTC). Nếu ghi DT: HQ Nợ 1368/Có 511 (chi tiết nội bộ) + Nợ 632/Có 156; loại trừ khi tổng hợp |
| PM-044 | INV-05, INV-04 | Kiểm kê thiếu chưa rõ nguyên nhân | 1381 | 156 / 152 / 153 | SL thiếu × giá vốn | C, I, W | Xử lý: PM-046 | TT133 giống |
| PM-045 | INV-05, INV-04 | Kiểm kê thừa chưa rõ nguyên nhân | 156 / 152 | 3381 | SL thừa × giá vốn hiện hành | C, I, W | Xử lý: PM-046 | TT133 giống |
| PM-046 | INV-04 | Xử lý chênh lệch kiểm kê theo quyết định | Thiếu: 632 (hao hụt định mức) / 1388 / 334 (bắt bồi thường) / 811 — Thừa: 3381 | Thiếu: 1381 — Thừa: 632 / 711 / 331 (trả lại NCC) | Theo biên bản xử lý (reason code) | C, I, P/EMP | — | Reason code → account determination |
| PM-047 | INV-06 | Recost forward (chứng từ lùi ngày/âm kho) trong kỳ mở | 632 hoặc 156 | 156 hoặc 632 | Delta giá vốn = mới − đã ghi; phần còn tồn vào 156, phần đã xuất vào 632 (ALG-03/04) | C, I, W, ref movement gốc | Không sửa movement cũ; journal adjustment ở kỳ mở | Kỳ đã đóng → INV-11 (tier E) |

### 2.4 Tiền, tạm ứng, vay

| PM-ID | Catalog ID | Sự kiện/chứng từ | Nợ | Có | Số tiền/căn cứ | Dimension bắt buộc | Đảo/điều chỉnh | Ghi chú TT133/pack |
|---|---|---|---|---|---|---|---|---|
| PM-050 | CAS-02 | Thu/chi khác (phiếu thu/chi, báo có/nợ) | 111/112 hoặc TK đối ứng | TK đối ứng hoặc 111/112 | Theo chứng từ; TK đối ứng từ loại thu/chi cấu hình | C, CUR, CC (nếu chi phí) | Đảo khi hủy | — |
| PM-051 | CAS-03 | Chuyển tiền giữa hai tài khoản (khác ngày/khác ngân hàng) | 113 → 112 (TK đích) | 112 (TK nguồn) → 113 | Số chuyển | C, CUR, tài khoản ngân hàng | Đảo từng đầu | TT99 giữ 113. TT133 không có 113 (cần xác minh) → dùng TK trung gian cấu hình hoặc ghi thẳng |
| PM-052 | CAS-03, CAS-05 | Phí chuyển tiền/phí ngân hàng | 6427 (hoặc 6417); 1331 | 112 | Theo sao kê/HĐ phí | C, CC, TX | — | TT133: 6422 |
| PM-053 | CAS-03, FIN-09 | Chuyển đổi ngoại tệ (bán USD lấy VND) | 112 (VND); 635 nếu lỗ | 112 (USD, tỷ giá ghi sổ); 515 nếu lãi | VND nhận thực tế vs giá trị ghi sổ USD | C, CUR | — | — |
| PM-054 | CAS-05 | Lãi tiền gửi từ đối chiếu ngân hàng | 112 | 515 | Theo sao kê | C | — | — |
| PM-055 | AP-09 | Tạm ứng cho nhân viên | 141 | 111 / 112 | Số duyệt tạm ứng | C, EMP | Đảo khi hủy | TT133 giống |
| PM-056 | AP-09 | Hoàn ứng (thanh toán tạm ứng) | 642x / 641x / 627x / 152 / 156; 1331 | 141 | Theo chứng từ hợp lệ của expense claim | C, EMP, CC, TX | — | — |
| PM-057 | AP-09 | Chênh lệch tạm ứng: thừa nộp lại / trừ lương / chi bổ sung | Thừa: 111 hoặc 334 — Thiếu: 141 | Thừa: 141 — Thiếu: 111 | Chênh lệch | C, EMP | — | Trừ lương cần đồng ý NLĐ — policy |
| PM-058 | CAS-11 | Nhận giải ngân khoản vay | 112 | 341 (chi tiết 3411 Các khoản đi vay) | Theo khế ước | C, CT, CUR | Đảo khi hủy | TT133: 3411 Vay |
| PM-059 | CAS-11 | Dồn tích lãi vay cuối kỳ | 635 | 335 | Gốc × lãi suất × số ngày/cơ sở ngày hợp đồng | C, CT | Không đảo tự động; trả lãi tất toán 335 | Lãi vốn hóa (Nợ 241) — ngoài tier S, Q11 |
| PM-060 | CAS-11 | Trả gốc/trả lãi | 341; 335 (lãi đã dồn); 635 (lãi phát sinh chưa dồn) | 112 | Theo lịch trả nợ | C, CT | — | Vay ngoại tệ: chênh lệch tỷ giá như PM-031 |

### 2.5 TSCĐ, CCDC, chi phí chờ phân bổ, dự phòng

| PM-ID | Catalog ID | Sự kiện/chứng từ | Nợ | Có | Số tiền/căn cứ | Dimension bắt buộc | Đảo/điều chỉnh | Ghi chú TT133/pack |
|---|---|---|---|---|---|---|---|---|
| PM-070 | AST-03, AST-04 | Trích khấu hao kỳ | 6274 / 6414 / 6424 (theo CC của tài sản) | 2141 (hữu hình) / 2143 (vô hình) | Lịch khấu hao ALG-30 | C, AS, CC | Rerun idempotent; sai → điều chỉnh kỳ mở | TT133: 154/6421/6422; Có 2141/2143 |
| PM-071 | AST-06 | Thanh lý/nhượng bán — ghi giảm | 2141/2143 (lũy kế); 811 (giá trị còn lại) | 211 / 213 (nguyên giá) | Đến ngày thanh lý (dừng khấu hao) | C, AS | Đảo nếu hủy giao dịch | TT133 giống |
| PM-072 | AST-06 | Thu từ thanh lý | 131 / 112 | 711; 33311 | Giá bán | C, P, AS, TX | — | — |
| PM-073 | AST-06 | Chi phí thanh lý | 811; 1331 | 111 / 112 / 331 | Theo chứng từ | C, AS, TX | — | — |
| PM-074 | AST-09 | Xuất CCDC dùng nhiều kỳ | 242 | 153 | Giá xuất CCDC | C, AS (mã CCDC), CC, EMP/vị trí | Thu hồi: ngược phần chưa phân bổ | TT99 đổi tên 242 thành "Chi phí chờ phân bổ". TT133: 242 "Chi phí trả trước" |
| PM-075 | AST-09 | Chi phí chờ phân bổ phát sinh (thuê nhà trả trước, sửa chữa) | 242; 1331 | 111 / 112 / 331 | Theo chứng từ | C, CC, TX | — | Sửa chữa không có nghĩa vụ: ghi 242, không trích dự phòng (tài liệu BTC) |
| PM-076 | AST-09 | Phân bổ 242 định kỳ | 6273 / 6413 / 6423 (theo CC) | 242 | Đường thẳng; kỳ cuối nhận phần còn lại (ALG-30) | C, AS, CC | Rerun idempotent | TT133: 154/6421/6422 |
| PM-077 | AST-09 | CCDC giá trị nhỏ phân bổ 1 lần | 6273 / 6413 / 6423 | 153 | Giá xuất | C, CC | — | Ngưỡng theo policy |
| PM-078 | FIN-21 | Trích lập dự phòng phải thu khó đòi | 6426 | 2293 | Theo tuổi nợ/mức rule pack | C, P | Hoàn nhập: Nợ 2293/Có 6426 | TT99: 2291 CKKD, 2292 tổn thất ĐT, 2293 phải thu khó đòi, 2294 giảm giá HTK, 2295 TS sinh học (mới). TT133: Nợ 6422, số hiệu 2291–2294 tương ứng |
| PM-079 | FIN-21 | Dự phòng giảm giá HTK | 632 | 2294 | Giá gốc − giá trị thuần có thể thực hiện | C, I | Hoàn nhập: Nợ 2294/Có 632 | — |
| PM-080 | FIN-21 | Dự phòng tổn thất đầu tư vào đơn vị khác | 635 | 2292 | Theo rule pack | C, P (đơn vị nhận ĐT) | Hoàn nhập ngược | — |
| PM-081 | AR-07 (M, ngoài S1) | Xóa nợ khó đòi đã lập dự phòng | 2293; expense role phần chưa lập | 131 / 1388 | Theo quyết định xử lý được duyệt | C, P | — | Q10: không nâng workflow write-off lên S1; FIN-21 S1 chỉ provision/hoàn nhập. Mapping này là reference cho M |

### 2.6 Thuế, lương/bảo hiểm

| PM-ID | Catalog ID | Sự kiện/chứng từ | Nợ | Có | Số tiền/căn cứ | Dimension bắt buộc | Đảo/điều chỉnh | Ghi chú TT133/pack |
|---|---|---|---|---|---|---|---|---|
| PM-090 | TAX-02, TAX-05 | Khấu trừ VAT cuối kỳ | 33311 | 1331 / 1332 | min(VAT đầu ra, VAT đầu vào được khấu trừ) theo tờ khai | C, B (nếu kê khai riêng chi nhánh), TX | Điều chỉnh khi khai bổ sung | TT133 giống |
| PM-091 | TAX-05, CAS-02 | Nộp thuế (VAT/TNDN/TNCN/khác) | 3331 / 3334 / 3335 / 333x | 112 | Theo giấy nộp tiền | C, TX | — | — |
| PM-092 | TAX-09 | Ghi nhận chi phí thuế TNDN hiện hành tạm tính quý | 82111 | 3334 | Chi phí thuế tạm tính được duyệt, **không phải tiền đã nộp** | C, TX | Quyết toán điều chỉnh chi phí: PM-093; nộp tiền: PM-091 | TT99 tách 8211 → 82111/82112; TT133: 821 không cấp 2; mapping chờ chuyên gia |
| PM-093 | TAX-09 | Quyết toán TNDN năm: tăng/giảm chi phí thuế đã ghi nhận | Tăng: 82111 — Giảm: 3334 | Tăng: 3334 — Giảm: 82111 | Thuế hiện hành theo quyết toán − **chi phí thuế đã ghi nhận**, không trừ tiền tạm nộp | C, TX | Sai sót trọng yếu năm trước → policy Q12 | Tiền nộp thừa/thiếu là số dư 3334 sau PM-091; không tự giảm chi phí vì đã nộp dư |
| PM-094 | TAX-10 | Thuế nhà thầu — mẫu khấu trừ từ khoản phải trả gross | (a) chi phí/tài sản C + VAT khấu trừ V; (b) 331: V | (a) 331: C+V; (b) TK VAT nộp thay: V | C/V là đầu ra đã duyệt của rule pack; VAT không khấu trừ cộng vào chi phí/tài sản theo policy | C, P, TX, CUR | Điều chỉnh bằng delta theo nguồn | Tách hai bút toán cân bằng, không vừa Có 331 gross vừa Có VAT ở cùng bước. Net contract cần gross-up riêng; TK VAT/TNDN nộp thay theo Q15, numeric binding được xác minh trong pack |
| PM-095 | TAX-10 | Khấu trừ TNDN nhà thầu từ công nợ khi thanh toán | 331 | TK TNDN nhà thầu được Q15 duyệt | T theo rule pack; tiền trả NCC = C+V−V−T trong mẫu PM-094 | C, P, TX | — | Khả năng khấu trừ VAT/được trừ TNDN và gross-up theo hợp đồng, chứng từ, pháp luật đã xác minh; không mặc định mọi hợp đồng net là chi phí không được trừ |
| PM-096 | TAX-06, TAX-11 | Khấu trừ TNCN (lương; thu nhập vãng lai) | 334 / 331 | 3335 | Đầu ra ALG-31 / tỷ lệ khấu trừ | C, EMP/P, TX | Quyết toán năm: điều chỉnh 3335 | TT133 giống |
| PM-097 | PAY-09 (chi phí lương: FIN-03 tại S) | Chi phí lương phải trả | 622 / 6271 / 6411 / 6421 | 334 | Bảng lương đã duyệt (payroll engine PAY-02 là tier M) | C, CC, EMP | Đảo/điều chỉnh bằng bảng lương bổ sung | TT133: 154 / 6421 / 6422. TT99 334 không còn 3341/3348 cấp 2 |
| PM-098 | PAY-09, FIN-03 (template import lương S1) | BHXH/BHYT/BHTN/KPCĐ phần DN | 622 / 6271 / 6411 / 6421 | 3383 BHXH; 3384 BHYT; 3386 BHTN; 3382 KPCĐ | min(lương đóng, trần) × tỷ lệ rule pack (ALG-31) | C, CC, EMP | Báo giảm/truy thu: điều chỉnh delta | **TT133: BHTN = 3385**; TT99/TT200: BHTN = 3386 |
| PM-099 | PAY-09, FIN-03 (template import lương S1) | BHXH/BHYT/BHTN phần NLĐ khấu trừ lương | 334 | 3383; 3384; 3386 | Như trên, tỷ lệ NLĐ | C, EMP | — | TT133: 3385 |
| PM-100 | PAY-09, CAS-02 | Nộp BH, KPCĐ; trả lương | 3382 / 3383 / 3384 / 3386; 334 | 112 / 111 | Theo thông báo cơ quan BHXH; bảng thanh toán lương | C | — | — |

### 2.7 Chi nhánh, đóng kỳ, số dư đầu, quy đổi

| PM-ID | Catalog ID | Sự kiện/chứng từ | Nợ | Có | Số tiền/căn cứ | Dimension bắt buộc | Đảo/điều chỉnh | Ghi chú TT133/pack |
|---|---|---|---|---|---|---|---|---|
| PM-110 | FIN-19 | Trụ sở cấp vốn cho chi nhánh hạch toán phụ thuộc | HQ: 1361 — CN: 112 | HQ: 112 — CN: 3361 | Số cấp | C, B (2 phía) | Thu hồi: ngược | TT99: 1361/3361 vốn KD; 1362/3362 CLTG; 1363/3363 chi phí đi vay đủ điều kiện vốn hóa; 1368/3368 khác. TT133: chỉ 1361/1368, 3361/3368 |
| PM-111 | FIN-19 | Thu/chi hộ, phân bổ chi phí nội bộ | Bên chi hộ: 1368 — Bên nhận: chi phí/tài sản | Bên chi hộ: 112 — Bên nhận: 3368 | Theo chứng từ nội bộ | C, B (2 phía), CC | — | Hai đầu cùng transaction; 1368 ≡ 3368 khi tổng hợp → loại trừ |
| PM-112 | FIN-09 | Đánh giá lại khoản mục tiền tệ gốc ngoại tệ cuối kỳ (phương án A: qua 413) | Lãi: 131/112/1388 (tài sản tăng); 331/341 (nợ phải trả ngoại tệ giảm) — Lỗ: 413 | Lãi: 413 — Lỗ: 331/341 (nợ phải trả tăng); 131/112/1388 (tài sản giảm) | Số dư nguyên tệ × (tỷ giá cuối kỳ − tỷ giá ghi sổ) | C, P/CT/tài khoản ngân hàng, CUR | Không đảo đầu kỳ sau (VN); tỷ giá mới thành tỷ giá ghi sổ — Q3 | TT133: qua 413 rồi kết chuyển |
| PM-113 | FIN-09 | Kết chuyển 413 cuối kỳ (phương án A) | 413 (lãi thuần) / 635 | 515 / 413 (lỗ thuần) | Số dư 413 sau đánh giá lại | C, CUR | — | Trình bày thuần lãi/lỗ trên BCKQKD |
| PM-114 | FIN-09 | Đánh giá lại cuối kỳ (phương án B TT99: ghi thẳng) | Lãi: khoản mục — Lỗ: 635 | Lãi: 515 — Lỗ: khoản mục | Như PM-112 | như PM-112 | — | Tài liệu BTC về TT99: "có thể ghi ngay 515, 635 rồi bù trừ, không nhất thiết phải qua 413"; không vốn hóa CLTG vào tài sản dở dang |
| PM-115 | FIN-18 | Kết chuyển giảm trừ doanh thu | 511 | 521 | Số dư 521 | C, B, I/CC theo policy | Chạy lại: idempotent theo kỳ | TT133: không có bước này |
| PM-116 | FIN-18 | Kết chuyển doanh thu, thu nhập | 511; 515; 711 | 911 | Số dư cuối kỳ | C, B | — | — |
| PM-117 | FIN-18 | Kết chuyển chi phí | 911 | 632; 635; 641; 642; 811; 821 (82111, 82112) | Số dư cuối kỳ | C, B | — | TT133: không có 641 (dùng 6421) |
| PM-118 | FIN-18, TAX-09 | Kết chuyển lãi / lỗ | Lãi: 911 — Lỗ: 4212 | Lãi: 4212 — Lỗ: 911 | Số dư 911; sau bước này 911 = 0 | C | — | — |
| PM-119 | FIN-18 | Đầu năm: chuyển LNST năm nay sang lũy kế | 4212 (nếu dư Có) / 4211 | 4211 / 4212 (nếu dư Nợ) | Số dư 4212 ngày cuối năm trước | C | Một lần/năm, idempotent | TT99: 4211 "LNST chưa phân phối lũy kế đến cuối năm trước", 4212 "...năm nay". TT133 giữ tên cũ |
| PM-120 | INT-11 | GL opening cutover — **đủ mọi account, gồm control accounts**, đúng một lần | Các số dư Nợ theo bảng cân đối nguồn đã khóa | Các số dư Có theo cùng bảng cân đối | Một opening batch cân bằng, source/hash/version/cutoff rõ | C, B và dimension bắt buộc | Sai: đảo batch có reference rồi import revision/key mới; retry batch cũ giữ key cũ | Q9 đã chọn: không OB-CLR/plug; không loại control accounts khỏi GL. Lô chưa cân không commit; chưa khớp PM-121 không mở nghiệp vụ |
| PM-121 | INT-11 | Opening chi tiết AR/AP/advance/stock/asset/CCDC/tax và đối tượng | — | — | Seed open items/layers/books **không sinh GL**, liên kết batch PM-120 | Như từng source account/party/item/warehouse/asset/tax | Sửa theo batch revision/audit và reconcile lại | Q9: chi tiết đủ cả dư Nợ/dư Có và UOM/value; Σ chi tiết bằng control balances PM-120 theo cutoff; không ghi lần hai vào GL |
| PM-122 | FIN-20 | Quy đổi BCTC sang VND khi đơn vị tiền tệ kế toán là ngoại tệ | — | — | **Không phải bút toán**: là phép quy đổi báo cáo theo tỷ giá từng loại khoản mục (ALG-15) | C, policy version | — | Tài liệu BTC: CLTG do chuyển đổi BCTC trình bày trong vốn chủ sở hữu. Nếu chuẩn/rule pack yêu cầu ghi sổ thì phải lập ADR |
| PM-123 | FIN-05, FIN-03 | Trích trước chi phí (accrual) và hoàn nhập | 6xx | 335 | Theo lịch accrual | C, CC | Đảo đầu kỳ sau hoặc khi chi phí thực tế phát sinh (theo schedule) | — |
| PM-124 | FIN-02, FIN-04 | Dòng làm tròn khi quy đổi functional currency | rounding_loss role (template 811) | rounding_gain role (template 711) | Delta có provenance và nằm trong bound Q8 đã chọn | C, CUR, policy/rate snapshot | Vượt bound → lỗi, không post | Khác realized FX 515/635; numeric binding theo pack được xác minh, không plug chênh lệch không giải thích được |

**Ranh giới ghi sổ và phát hành pháp lý.** PM-001 mô tả trường hợp thời điểm ghi nhận doanh thu và lập hóa đơn trùng nhau theo policy Q16; không buộc chờ provider/CQT để ghi nhận doanh thu đã đủ điều kiện, không tự ghi doanh thu khi chỉ cấp số hóa đơn. Giao hàng, ghi nhận doanh thu/công nợ, phát hành HĐĐT và điều chỉnh phải có state/reference riêng, đối soát cutoff; mapping cho hàng đã giao chưa lập hóa đơn cần kế toán duyệt trước coding. Thay thế hóa đơn chỉ đổi thông tin phi tiền tệ không tự sinh thêm doanh thu/thuế hoặc đảo journal nếu policy không yêu cầu.

**Ba chế độ kế toán.** [ERP-COUNTRY-PACK-VN](ERP-COUNTRY-PACK-VN.md) bổ sung mapping role/report và VN-F01..07 cho TT99/TT133/TT58, cùng contract hiệu lực/legal binding. TT58 có thiết kế và fixtures logic nhưng numeric accounts/mẫu chính thức còn `legal_binding_pending` vì chưa lấy được nguồn gốc đáng tin cậy. Không coi fixture synthetic là positive statutory conformance hoặc fallback TT99 để hoàn tất TT58; yêu cầu FIN-17 S1 và gate vẫn giữ đủ ba profile.

## 3. Fixture ví dụ (VND, cân tuyệt đối)

Giả định chung: VAT 10%, tỷ lệ BH/thuế TNDN là giá trị minh họa, không phải số rule pack đã duyệt. Mỗi fixture là input cho golden test.

**F1 — Bán hàng có VAT và CKTM (PM-001/002/004).** 100 sp × 200.000 = 20.000.000; CKTM 5% trên HĐ = 1.000.000.

| Bước | Nợ | Có | Số tiền |
|---|---|---|---|
| Doanh thu net | 131 | 511 | 19.000.000 |
| VAT đầu ra | 131 | 33311 | 1.900.000 |
| Giá vốn | 632 | 156 | 12.000.000 |
| CKTM sau (HĐ điều chỉnh giảm 500.000) | 521 | 131 | 500.000 |
| VAT của CKTM sau | 33311 | 131 | 50.000 |
| **Tổng** | 33.450.000 | 33.450.000 | Dư 131 = 20.350.000 |

**F2 — Bán ngoại tệ, thu tiền, đánh giá lại (PM-001/012/112/113).** HĐ xuất khẩu 1.000 USD, VAT 0% (giả định đủ điều kiện), tỷ giá ghi nhận 25.000. Thu 600 USD khi tỷ giá 25.300. Cuối kỳ tỷ giá 24.900.

| Bước | Nợ | Có | Số tiền |
|---|---|---|---|
| Doanh thu | 131 (USD 1.000) | 511 | 25.000.000 |
| Thu tiền 600 USD | 112 (USD 600 × 25.300) | 131 (600 × 25.000) | 15.180.000 = 15.000.000 + 180.000 |
| Lãi tỷ giá đã thực hiện | (trong dòng trên) | 515 | 180.000 |
| Đánh giá lại 131 còn 400 USD: 400 × (24.900 − 25.000) | 413 | 131 | 40.000 |
| Đánh giá lại 112 còn 600 USD: 600 × (24.900 − 25.300) | 413 | 112 | 240.000 |
| Kết chuyển 413 (lỗ thuần) | 635 | 413 | 280.000 |
| **Tổng** | 40.740.000 | 40.740.000 | 413 = 0; 131 = 9.960.000 (= 400 × 24.900); 112 = 14.940.000 (= 600 × 24.900) |

Phương án B (PM-114): hai dòng đánh giá lại ghi thẳng Nợ 635 thay vì 413, bỏ bước kết chuyển; kết quả BCKQKD như nhau.

**F3 — Mua nhập kho có VAT và chi phí mua (PM-020/024).** 500 kg × 40.000 = 20.000.000 + VAT 2.000.000 (NCC A); vận chuyển 1.000.000 + VAT 100.000 (NCC B).

| Nợ | Có | Số tiền |
|---|---|---|
| 152 | 331 (A) | 20.000.000 |
| 1331 | 331 (A) | 2.000.000 |
| 152 | 331 (B) | 1.000.000 |
| 1331 | 331 (B) | 100.000 |
| **Tổng** | | 23.100.000 = 23.100.000; giá gốc 152 = 21.000.000 (42.000/kg) |

**F4 — Xuất kho giá bình quân gia quyền cuối kỳ (PM-002, ALG-04).** Tồn đầu 100 × 50.000 = 5.000.000; nhập 200 × 51.000 = 10.200.000; đơn giá BQ = 15.200.000 / 300 = 50.666,666…; xuất 100.

| Nợ | Có | Số tiền | Ghi chú |
|---|---|---|---|
| 632 | 156 | 5.066.667 | 100 × 50.666,67 làm tròn VND (half-up) |
| — | — | Tồn cuối = 15.200.000 − 5.066.667 = 10.133.333 | Tồn lấy phần còn lại, không nhân lại đơn giá → không tạo lệch |

**F5 — Tạm ứng, hoàn ứng (PM-055/056/057).** Tạm ứng 5.000.000; chi công tác hợp lệ 3.800.000 + VAT 380.000; nộp lại 820.000.

| Bước | Nợ | Có | Số tiền |
|---|---|---|---|
| Tạm ứng | 141 | 111 | 5.000.000 |
| Hoàn ứng chi phí | 6428 | 141 | 3.800.000 |
| VAT | 1331 | 141 | 380.000 |
| Nộp lại | 111 | 141 | 820.000 |
| **Tổng** | 10.000.000 | 10.000.000 | Dư 141 = 0 |

**F6 — CCDC phân bổ 3 kỳ qua 242 (PM-074/076, ALG-30).** CCDC 10.000.000, bộ phận quản lý.

| Kỳ | Nợ | Có | Số tiền |
|---|---|---|---|
| Xuất dùng | 242 | 153 | 10.000.000 |
| Kỳ 1 | 6423 | 242 | 3.333.333 |
| Kỳ 2 | 6423 | 242 | 3.333.333 |
| Kỳ 3 (nhận phần còn lại) | 6423 | 242 | 3.333.334 |
| **Tổng** | 20.000.000 | 20.000.000 | Dư 242 = 0 |

**F7 — Lương và bảo hiểm (PM-096..100).** Lương 20.000.000 (bộ phận QLDN) = lương đóng BH (dưới trần). Tỷ lệ minh họa: DN BHXH 17,5%, BHYT 3%, BHTN 1%, KPCĐ 2%; NLĐ BHXH 8%, BHYT 1,5%, BHTN 1%. TNCN khấu trừ 150.000 (giả định đầu ra ALG-31).

| Bước | Nợ | Có | Số tiền |
|---|---|---|---|
| Lương phải trả | 6421 | 334 | 20.000.000 |
| BHXH DN | 6421 | 3383 | 3.500.000 |
| BHYT DN | 6421 | 3384 | 600.000 |
| BHTN DN | 6421 | 3386 | 200.000 |
| KPCĐ DN | 6421 | 3382 | 400.000 |
| BHXH NLĐ | 334 | 3383 | 1.600.000 |
| BHYT NLĐ | 334 | 3384 | 300.000 |
| BHTN NLĐ | 334 | 3386 | 200.000 |
| TNCN | 334 | 3335 | 150.000 |
| Trả lương | 334 | 112 | 17.750.000 |
| Nộp BH (3383 5.100.000; 3384 900.000; 3386 400.000) | 3383/3384/3386 | 112 | 6.400.000 |
| **Tổng** | 51.100.000 | 51.100.000 | Dư 334 = 0; chi phí DN = 24.700.000; 3382 còn 400.000 (KPCĐ nộp riêng). TT133: BHTN ghi 3385 |

**F8 — Kết chuyển 911 cuối kỳ (PM-115..119).** Số dư trước kết chuyển: 511 Có 45.000.000; 521 Nợ 500.000; 515 Có 180.000; 711 Có 300.000; 632 Nợ 25.250.000; 635 Nợ 40.000; 641 Nợ 2.000.000; 642 Nợ 8.000.000; 811 Nợ 190.000. TNDN giả định 20% không có điều chỉnh.

| Bước | Nợ | Có | Số tiền |
|---|---|---|---|
| Giảm trừ DT | 511 | 521 | 500.000 |
| Kết chuyển DT/thu nhập | 511 (44.500.000); 515 (180.000); 711 (300.000) | 911 | 44.980.000 |
| Kết chuyển chi phí | 911 | 632 (25.250.000); 635 (40.000); 641 (2.000.000); 642 (8.000.000); 811 (190.000) | 35.480.000 |
| Chi phí TNDN (lợi nhuận trước thuế 9.500.000) | 82111 | 3334 | 1.900.000 |
| Kết chuyển 821 | 911 | 82111 | 1.900.000 |
| Kết chuyển lãi | 911 | 4212 | 7.600.000 |
| **Tổng** | 92.360.000 | 92.360.000 | 911 = 0 |
| Đầu năm sau (PM-119) | 4212 | 4211 | 7.600.000 |

**F9 — Chuyển tiền nội bộ qua 113 có phí (PM-051/052).** Chuyển 50.000.000 từ NH A sang NH B; phí 20.000 + VAT 2.000.

| Nợ | Có | Số tiền |
|---|---|---|
| 113 | 112 (NH A) | 50.000.000 |
| 112 (NH B) | 113 | 50.000.000 |
| 6427 | 112 (NH A) | 20.000 |
| 1331 | 112 (NH A) | 2.000 |
| **Tổng** | | 100.022.000 = 100.022.000; 113 = 0 |

**F10 — Vay và dồn tích lãi (PM-058/059).** Vay 1.000.000.000, lãi 9%/năm, kỳ 30 ngày, cơ sở 365 ngày.

| Nợ | Có | Số tiền |
|---|---|---|
| 112 | 3411 | 1.000.000.000 |
| 635 | 335 | 7.397.260 (= 1.000.000.000 × 9% × 30/365 = 7.397.260,27, làm tròn) |

## 4. Policy thiết kế đã chốt — Q1..Q18

Các quyết định dưới đây được agent chọn theo ủy quyền người dùng, chi tiết/owner/rủi ro ở [ERP-DECISIONS](ERP-DECISIONS.md) §4. Chuyên gia xác minh binding/hiệu lực trước activation/phát hành; không yêu cầu người dùng tự viết lại chính sách thông thường.

| # | Chủ đề | Lựa chọn cần chốt | Ảnh hưởng |
|---|---|---|---|
| Q1 | Chế độ kế toán theo company | TT99 cho pilot trade; TT133 và TT58 là profile độc lập vẫn thuộc FIN-17 S1. Chọn regime theo legal applicability/fiscal year; không tự đổi khi đã có posted data; migration regime từ năm mới có reconciliation | Phiên bản CoA, BCTC, account determination |
| Q2 | Phương pháp giá vốn mặc định | Bình quân di động cho hàng thường; FIFO cho nhóm được cấu hình, đích danh khi tracking yêu cầu. Engine vẫn hỗ trợ đủ các phương pháp INV-06; đổi phương pháp từ kỳ mới, không trộn book. Negative stock mặc định cấm | INV-06, PM-002/047 |
| Q3 | Tỷ giá | AR/AP settlement dùng carrying-rate lineage; bank ngoại tệ dùng carrying weighted average; rate giao dịch thực tế và closing buy-assets/sell-liabilities của ngân hàng giao dịch được snapshot theo policy. Chọn Vietcombank làm nguồn mẫu cấu hình, không auto-fetch/suy tỷ giá hay dùng rate ngày nay sửa lịch sử. Đánh giá lại không tự đảo đầu kỳ sau; legal pack xác nhận rule VN | FIN-09, PM-012/031/112–114 |
| Q4 | Đánh giá lại cuối kỳ | Mặc định phương án A: FX revaluation qua 413 rồi kết chuyển ròng 515/635. Phương án B chỉ khi profile/regime đã duyệt cho phép | PM-112–114 |
| Q5 | Giảm doanh thu | CK trên dòng/HĐ ghi net; CK thương mại sau kỳ ghi sales-reduction role (TT99 dự kiến 521, TT133 dự kiến 511). Sai giá/HĐ là delta theo original revenue role, không mặc định mọi giảm đều là CKTM; promotion phải có loại nghiệp vụ explicit | PM-003–009 |
| Q6 | Hàng về chưa có HĐ | GRNI role riêng, template TT99/133 dự kiến chi tiết 331; nhận tạm và AP invoice phân loại riêng, đối soát 331 = AP đã HĐ + GRNI, không nhập GRNI lần hai vào AP invoice | PM-021/022 |
| Q7 | Chuyển kho in-transit | In-transit là stock location/state trong cùng company; GL chỉ khi account/financial dimension đổi. Không dùng 151 mặc định cho chuyển kho nội bộ | PM-042 |
| Q8 | Dòng rounding | Rounding có role `rounding_gain/loss`, template TT99/133 dự kiến 711/811 (khác realized FX 515/635); delta phải có provenance từ rounding. Giới hạn mặc định min(100 minor units, ceil(số thành phần làm tròn/2) minor units); vượt → fail/review, không plug tùy ý | PM-124 |
| Q9 | Số dư đầu kỳ | **GL opening import đầy đủ đúng một lần; subledger/stock/asset opening không sinh GL lần nữa**, chỉ liên kết/reconcile tới opening batch. Không dùng OB-CLR mặc định. Chặn mở nghiệp vụ nếu count/tiền/quantity/control totals chưa khớp | PM-120/121 |
| Q10 | Xóa nợ | S1 có provision FIN-21; workflow write-off AR-07 vẫn M, không nâng tier hoặc xây chức năng riêng ở S1. Bút toán tay được kiểm soát không thay workflow ngoài scope | PM-081 |
| Q11 | Lãi vay vốn hóa | CAS-11 S1 accrual lãi theo hợp đồng; capitalization tự động không thuộc S1. Nếu nghiệp vụ đủ điều kiện vốn hóa, dùng FIN-03 được duyệt theo pack; không tự expense sai chỉ vì automation chưa có | PM-059 |
| Q12 | Sai sót năm trước | Mọi lỗi ảnh hưởng năm đã khóa đều bắt review (ngưỡng tự xử lý = 0); không auto-post vào 4211, không auto-reopen. Phân loại materiality/tax/restatement có policy/chuyên môn và evidence; adjustment qua kỳ mở hoặc controlled reopen | PM-093 |
| Q13 | Doanh thu nội bộ chi nhánh | Chi nhánh cùng legal entity chuyển theo cost, không ghi internal revenue mặc định; books riêng dùng due-to/from và loại trừ khi tổng hợp | PM-043 |
| Q14 | TK cấp 2/3 tự mở | CoA template theo account role/regime/version; company tự mở chi tiết hợp lệ. Currency/bank/warehouse/party là typed dimensions, không hardcode một số TK con thay mọi dimension | MDM-06, báo cáo |
| Q15 | Thuế nhà thầu, nhập khẩu | FCT/import dùng tax-kind dimensions; template FCT VAT payable tách role, CIT payable dự kiến 3338 theo mapping được duyệt. Net/gross gross-up là rule versioned; VAT/chi phí không tự coi được khấu trừ/được trừ nếu chưa đủ evidence | PM-094/095 |
| Q16 | Thời điểm ghi nhận doanh thu | Trade nhận doanh thu khi đã chuyển quyền kiểm soát và đủ điều kiện recognition; không buộc trùng ngày provider phát hành HĐ. Unbilled receivable/revenue role riêng có cutoff/tie-out; prepayment không tự là revenue | SAL-05/06, cutoff |
| Q17 | BH/TNCN | Thuế/BH đọc bảng effective version được xác minh; các số trong research cũ không tự thành production default. Golden tests dùng synthetic policy có nhãn; statutory pack thiếu binding/approval/effectivity → fail-closed, không âm thầm áp tỷ lệ 0 hoặc giá trị đoán | PM-096–099 |
| Q18 | Chủ cấp số HĐĐT và kết quả không chắc chắn | VNPT adapter mặc định **provider sở hữu legal invoice number/series**, ERP sở hữu internal request/reference và dedup; chỉ lưu số pháp lý khi có kết quả authoritative. Không tạo hai counter cạnh tranh. Unknown → tra cứu/reconcile, không cấp lại/gửi request mới; đổi provider giữ lịch sử và series/ownership effective version | TAX-03/12, DOC-06, V-NUM-01, UAT-10 |

## 5. Khác biệt TT99 so với TT200 ảnh hưởng posting

| Thay đổi | Ảnh hưởng posting/ERP | Nguồn |
|---|---|---|
| Hiệu lực 01/01/2026, áp dụng cho năm tài chính bắt đầu từ/sau ngày này; thay TT200; DNNVV được chọn TT99 hoặc tiếp tục TT133 | CoA có phiên bản theo năm tài chính của company | [1], [2], [6] |
| DN tự bổ sung/sửa TK (tên, số hiệu, kết cấu, phương pháp) không cần BTC chấp thuận, phải ban hành quy chế hướng dẫn nội bộ | CoA cấu hình được; mọi thay đổi có version, audit, tài liệu | [3] |
| Bỏ cấp 2 của 111, 112, 113, 156 (1561/1562/1567), 211, 213, 334, 511, 521 (theo bản trích Phụ lục II) | Không hardcode 1122, 5211, 1562…; dùng dimension/TK tự mở | [1] (cần đối chiếu bản PDF gốc) |
| Bỏ TK 1562 → chi phí thu mua vào giá gốc 156 | PM-024 | [1], [4] |
| Bỏ TK 611, 631 (kiểm kê định kỳ không còn TK riêng), 161, 417, 441, 461, 466; 1385, 3385 (cổ phần hóa) | Tier S chỉ kê khai thường xuyên; số dư 441/466 chuyển 4118 khi chuyển đổi | [1], [3], [4] |
| TK mới: 215 Tài sản sinh học, 2295 DP tổn thất TS sinh học, 1383 Thuế TTĐB hàng NK, 2414 Nâng cấp cải tạo TSCĐ, 332 Phải trả cổ tức/lợi nhuận, 6275/6415 Thuế, phí, lệ phí | PM-034; chi trả cổ tức dùng 332 (số dư 338 chuyển sang) | [1], [3], [4] |
| 8211 tách 82111 (theo Luật TNDN) / 82112 (bổ sung theo thuế tối thiểu toàn cầu) | PM-092/093/117 | [1], [4] |
| 241: 2411 Mua sắm TSCĐ, 2412 XDCB, 2413 Sửa chữa/bảo dưỡng định kỳ, 2414 Nâng cấp cải tạo | PM-026; mapping chuyển 2413 cũ → 2414 | [1], [3] |
| Đổi tên: 112 Tiền gửi không kỳ hạn; 155 Sản phẩm; 158 Nguyên liệu, vật tư tại kho bảo thuế; 242 Chi phí chờ phân bổ; 3387 Doanh thu chờ phân bổ; 3411 Các khoản đi vay; 419 Cổ phiếu mua lại của chính mình; 4211 LNST chưa phân phối lũy kế đến cuối năm trước | Nhãn báo cáo, mẫu sổ | [1], [4], [5] |
| 136/336 thêm chi tiết 1363/3363 chi phí đi vay đủ điều kiện vốn hóa | FIN-19 | [1] |
| CLTG đánh giá lại có thể ghi thẳng 515/635, trình bày thuần; không vốn hóa CLTG vào tài sản dở dang; CLTG chuyển đổi BCTC vào vốn chủ sở hữu | PM-114, PM-122 | [3] |
| DN tự quyết ghi/không ghi DT, giá vốn khi luân chuyển nội bộ cho đơn vị trực thuộc | PM-043 | [3] |
| Giữ nguyên số hiệu 338x: 3381 TS thừa, 3382 KPCĐ, 3383 BHXH, 3384 BHYT, 3386 BHTN, 3388 | PM-098/099 không đổi so với TT200 | [1] |

Nguồn:
- [1] Công báo số 1565+1566 ngày 16/11/2025 — Phụ lục II TT 99/2025/TT-BTC (danh mục tài khoản): https://congbao.chinhphu.vn/van-ban/thong-tu-so-99-2025-tt-btc-46529.htm. Ghi chú: bản trích văn bản tự động bị lệch dòng tên TK; số hiệu đọc được, tên đã ghép theo thứ tự — MUST đối chiếu bản PDF gốc.
- [2] Toàn văn TT99 trên thuvienphapluat (chặn truy cập tự động, chỉ dùng metadata): https://thuvienphapluat.vn/van-ban/Doanh-nghiep/Thong-tu-99-2025-TT-BTC-huong-dan-Che-do-ke-toan-doanh-nghiep-565484.aspx
- [3] Tài liệu cập nhật TT99 của Bộ Tài chính (slide đào tạo, đăng trên thuvienphapluat): https://cdn.thuvienphapluat.vn/uploads/khoinghiep/2025/11/21/TAI%20LIEU%20CAP%20NHAT%20TT99%20CUA%20BTC.pdf
- [4] Nguồn thứ cấp (nhà cung cấp phần mềm, không chính thức): https://help.faonline.vn/faohelp/huong-dan-cap-nhat-thong-tu-99-2025-tt-btc-huong-dan-che-do-ke-toan-doanh-nghiep/ ; https://www.ketoan.vn/tin-tuc/thay-doi-trong-he-thong-tai-khoan-cua-thong-tu-99-2025-tt-btc/
- [5] Bảng TK TT99 (thuvienphapluat, tư vấn): https://thuvienphapluat.vn/chinh-sach-phap-luat-moi/vn/ho-tro-phap-luat/tu-van-phap-luat/105580/bang-he-thong-tai-khoan-ke-toan-moi-nhat-theo-thong-tu-99-2025-tt-btc
- [6] TT99 không thay TT133; dự thảo thay thế TT133: https://thuvienphapluat.vn/ma-so-thue/phap-luat-thue/thong-tu-992025-co-thay-the-thong-tu-1332016-che-do-ke-toan-doanh-nghiep-nho-va-vua-213873.html ; https://thuvienphapluat.vn/phap-luat-doanh-nghiep/bai-viet/thong-tu-thay-the-thong-tu-133-2016-tt-btc-che-do-ke-toan-doanh-nghiep-nho-va-vua-15644.html
- [7] TT133 (thứ cấp): 3385 BHTN, 642 gồm 6421 CPBH/6422 CPQLDN, không có 521: https://accgroup.vn/tai-khoan-bao-hiem-that-nghiep-theo-thong-tu-133 ; https://ketoanleanh.edu.vn/kinh-nghiem-ke-toan/he-thong-tai-khoan-ke-toan-theo-thong-tu-133.html

## 6. Chưa có nguồn chính thức / cần xác minh

| Nội dung | Tình trạng |
|---|---|
| Danh mục TK TT133 (3385 BHTN, không 521/641/113, 211 gồm 2111/2112/2113) | Chỉ nguồn thứ cấp [7] + hiểu biết chung; TT133 không có 113 chưa xác minh |
| Văn bản thay thế TT133; thông tin "TT 46/2025 sửa TT133" (TT 58/2026 đã có toàn văn, xem RESEARCH §5.1) | Chỉ thấy ở nguồn thứ cấp, chưa xác minh văn bản gốc |
| NĐ70/2025, TT32/2025: thủ tục HĐ điều chỉnh/thay thế, trả hàng, kỳ khai VAT phần chênh lệch | Chưa đọc văn bản gốc trong phiên này |
| Tỷ lệ BHXH/BHYT/BHTN/KPCĐ, trần, giảm trừ gia cảnh, biểu TNCN, thuế suất TNDN 2026, VAT giảm 8%, ngưỡng thanh toán không dùng tiền mặt | Fixture dùng giá trị minh họa; rule pack phải lấy từ văn bản có hiệu lực |
| TK hạch toán thuế nhà thầu (VAT nộp thay, TNDN nhà thầu) | Theo thông lệ, chưa có hướng dẫn TT99 cụ thể |
| Điều khoản TT99 về tỷ giá giao dịch thực tế/tỷ giá ghi sổ | Chưa đọc được nguyên văn (trích PDF lỗi font); chỉ có slide BTC [3] |
| Hướng dẫn GRNI, hàng đang chuyển kho nội bộ | Không có TK riêng trong TT99; đề xuất là thiết kế ERP |
