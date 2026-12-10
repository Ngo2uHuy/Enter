# Country pack VN — mapping, báo cáo và golden fixture contract

Phiên bản 1.0 — 07/12/2026. Scope: FIN-01/03/04/07/08/17/18/20, AR/AP/INV/CAS/TAX/AST và INT-11 ở S1; PAY-09 S2; phần payroll engine theo M. Đọc [posting matrix](ERP-POSTING-MATRIX.md), [quyết định Q1..Q18](ERP-DECISIONS.md), [research/legal register](ERP-RESEARCH.md) và [verification](ERP-VERIFICATION.md).

## 1. Quyết định và mức xác minh

Agent được giao tự chốt thiết kế: TT99 là default profile, TT133 và TT58 vẫn có trong phạm vi FIN-17 S1. **Không đồng nhất thiết kế profile với xác nhận pháp luật.** Lần đối chiếu bổ sung 07/12/2026 chưa lấy được bản TT58 gốc đáng tin cậy: URL toàn văn thứ cấp trả 403, search trả kết quả không đủ căn cứ, cổng VBPL chuyển về trang chủ. Không coi việc đó là bằng chứng TT58 không tồn tại/hết hiệu lực; không lấy nhầm TT58/2016 có cùng số đầu làm luật kế toán 2026.

Thiết kế/mapping role/fixtures cho TT58 dưới đây đã được chỉ định đầy đủ để code engine và validation. **Số hiệu tài khoản, tên/số mẫu báo cáo và điều khoản pháp lý TT58 chưa được chứng thực**; trạng thái là `design_complete_legal_binding_pending`, không phải statutory conformance pass. Không tự điền số TK/mẫu đoán, không bỏ TT58 khỏi scope, không fallback sang TT99/133 để báo hoàn thành TT58.

Evidence tra cứu ở [decisions/evidence.json](../.erp-research/decisions/evidence.json). Các mapping TT99/133 trong bảng cũng là seed candidate từ posting/research hiện có, cần đối chiếu nguồn gốc/hiệu lực trước kích hoạt production. Agent tiếp tục tra nguồn chính thức ở workstream legal; việc lập plan hoàn tất không thay chữ ký chuyên gia trước phát hành.

## 2. Pack contract bắt buộc

Mỗi pack có `country`, `regime_id`, `policy_version`, `legal_source[]` (URL/hash/điều khoản), `applicability`, `effective_from/to`, `fiscal_year_rule`, `tax_method`, `account_bindings`, `report_bindings`, `tax_parameters`, `rounding`, `numbering_owner`, `retention`, `status`, `approved_by/at`, `checksum` và `supersedes`.

- Status: `draft → researched → professionally_verified → approved → active → superseded`; fixture pack có `synthetic=true` và không có đường promote thành active production.
- `account_binding` gồm role → company CoA account/version + dimension rules/effectivity. Nhiều role có thể cùng account nếu regime cho phép, nhưng role/subledger/tax dimensions vẫn tách để đối soát; không suy số hiệu từ tên account tự do.
- `report_binding` gồm report role → official form/version/sections/lines, công thức tổng hợp, sign convention, notes, comparative period, export schema/validator/version. Không chỉ đổi title của mẫu TT99 thành TT58.
- Applicability/thuế khấu trừ hay trực tiếp/thu nhập hay doanh thu là các input đã được legal pack xác minh; không suy chỉ từ chữ “siêu nhỏ”. Role không áp dụng phải có rule/reference/expected alternative explicit, không silently bỏ entry.
- Nếu thiếu nguồn/approval/effective rule hoặc binding bắt buộc: `LEGAL_BINDING_NOT_APPROVED`/`ACCOUNT_MAPPING_MISSING`/`REPORT_TEMPLATE_UNAPPROVED`, giữ draft hoặc rollback posting/export pháp lý. Không tính tiền theo rate 0, không dùng chart pack khác.
- Chọn/chuyển regime theo fiscal year/applicability, không đổi pack hồi tố dữ liệu posted. Lưu checksum/policy/account/report revision vào chứng từ và evidence; tỷ giá/thuế/currency scale snapshot độc lập với setting hiện tại.

## 3. Mapping account role theo ba profile

Cột TT58 là **khóa binding bắt buộc** trong registry, không phải số tài khoản pháp lý. Khi xác minh nguồn, điền `legal_account_code`/template và evidence cho các khóa đó rồi chạy golden conformance. Bộ role này hoàn thiện thiết kế mapping nhưng không che việc chưa có numeric statutory binding. Item nguyên vật liệu/thành phẩm/CCDC dùng role riêng, không ép mọi hàng vào 156.

| Account role | Candidate TT99 | Candidate TT133 | TT58 binding bắt buộc | Đối soát/chính sách |
|---|---|---|---|---|
| cash | 111 | 111 | `tt58.account.cash` | Theo quỹ/currency/custodian |
| bank | 112 | 112 | `tt58.account.bank` | Bank account dimension, sao kê/cutoff |
| trade_receivable | 131 | 131 | `tt58.account.receivable` | Party/open item, cả số dư Có ứng trước |
| input_vat_recoverable | 1331/1332 | 1331/1332 | `tt58.account.input_tax` | Chỉ khi tax_method/điều kiện cho phép, nếu không đưa vào cost/expense theo rule |
| inventory_goods | 156 | 156 | `tt58.account.inventory_goods` | Stock ownership/value/warehouse |
| inventory_material | 152 | 152 | `tt58.account.inventory_material` | Vật tư và return lineage |
| inventory_finished | 155 | 155 | `tt58.account.inventory_finished` | Giá thành/finished movement |
| tools | 153 | 153 | `tt58.account.tools` | CCDC chưa xuất dùng |
| grni | Chi tiết 331 | Chi tiết 331 | `tt58.account.grni` | Receipt chưa HĐ tách khỏi invoiced AP |
| trade_payable | 331 | 331 | `tt58.account.payable` | Party/open item, cả số dư Nợ trả trước |
| output_vat_payable | 33311 | 33311 | `tt58.account.output_tax` | Tax code/register/kỳ, không cộng lẫn VAT phải nộp khác |
| pit_payable | 3335 | 3335 | `tt58.account.pit_payable` | Người nhận/withholding period |
| income_tax_payable | 3334 | 3334 | `tt58.account.income_tax_payable` | Chi phí thuế khác tiền đã nộp |
| salary_payable | 334 | 334 | `tt58.account.salary_payable` | Employee, kỳ/cutoff, nguồn lương đã duyệt |
| insurance_payable | 3383/3384/3386/3382 theo tax-kind | 3383/3384/3385/3382 theo tax-kind | `tt58.account.insurance_payable` | BHTN TT133 khác TT99, từng loại BH/kinh phí riêng |
| revenue | 511 | 511 | `tt58.account.revenue` | Recognition/tax date/source contract |
| sales_reduction | 521 | 511 chi tiết | `tt58.account.sales_reduction` | CK sau bán/return khác correction sai giá |
| cogs | 632 | 632 | `tt58.account.cogs` | Movement/cost layer/cutoff |
| selling_expense | 641 | 6421 | `tt58.account.selling_expense` | Cost center/policy |
| admin_expense | 642 | 6422 | `tt58.account.admin_expense` | Cost center/policy |
| finance_gain/loss | 515/635 | 515/635 | `tt58.account.finance_gain` / `tt58.account.finance_loss` | Realized/unrealized FX không double count |
| fx_revaluation_clearing | 413 | 413 | `tt58.account.fx_clearing` | Q4 phương án A, close rồi balance role về 0 theo policy |
| rounding_gain/loss | 711/811 | 711/811 | `tt58.account.rounding_gain` / `tt58.account.rounding_loss` | Q8; không dùng rounding để hấp thụ lỗi nghiệp vụ |
| prepaid | 242 | 242 | `tt58.account.prepaid` | Schedule/phần còn lại, CCDC/chi phí chờ phân bổ |
| fixed_asset | 211/213 | 211 chi tiết | `tt58.account.fixed_asset` | Asset book và original cost |
| accumulated_depreciation | 2141/2143 theo loại | 214 theo loại | `tt58.account.accumulated_depreciation` | Asset book/NBV/residual |
| income_tax_expense | 82111 theo pack | 821 | `tt58.account.income_tax_expense` | Thuế hiện hành đã ghi nhận, không lấy cash paid |
| capital/retained_earnings | 411/421 | 411/421 | `tt58.account.capital` / `tt58.account.retained_earnings` | Opening và close year, không plug chênh lệch cutover |

Role bổ sung cho loan/accrual/provision/unbilled/branch due-to/from/FCT/import theo PM-013/034/058/059/078..081/110..124 có registry cùng contract; phải có binding áp dụng trước post, không dùng suspense account không có owner để che thiếu mapping. Muốn dùng profile cho company phải giải quyết toàn bộ role của capability company bật, không chỉ các dòng có phát sinh fixture mẫu.

## 4. Mapping báo cáo, sổ và export

| Report role | Mapping dữ liệu / công thức | TT99/TT133 | TT58 |
|---|---|---|---|
| trial_balance | Opening Dr/Cr + movements Dr/Cr = closing theo ledger/account/currency/dimension | Sổ/TB nội bộ; account range theo pack | Cùng invariant, chart binding TT58 riêng |
| balance_sheet | Tài sản = nợ phải trả + vốn; netting/offset theo rule, không tùy tiện net AR/AP khác party | Bind đúng mẫu/line của chế độ và fiscal year | `tt58.report.financial_position` → form/line chính thức sau xác minh |
| income_statement | Revenue − reductions − COGS − expenses ± finance/other − tax | Mapping role + signed sums, notes theo pack | `tt58.report.operating_result`, không suy mẫu tương đương chỉ từ tên |
| cashflow_direct/indirect | Cash movement classification hoặc profit → noncash/working-capital adjustments, ending cash tie-out | Hai method FIN-08; mẫu/statutory applicability theo pack | `tt58.report.cashflow` nếu áp dụng; nếu không, report nội bộ vẫn đúng và không gắn nhãn mẫu pháp lý |
| notes | Chi tiết policy/CoA/AR/AP/asset/tax/FX theo required disclosures | Template versioned và reconciliation | `tt58.report.notes`/applicability; không bỏ thuyết minh bắt buộc bằng N/A tự đặt |
| general_journal/account_detail | Journal immutable, source/date/account/dimension/Dr/Cr, opening và totals | Form/columns theo hình thức sổ chọn | `tt58.book.journal`, `tt58.book.account_detail` |
| cash_bank/receivables/payables/stock/asset_books | Subledger authoritative, as-of cutoff, drill-down/source references | Source ACL + actual statutory form binding | `tt58.book.<role>`; dimension/company/field policy không thay đổi |
| income_tax_workpaper | Accrued expense/payable khác paid cash; allowable/nonallowable adjustments có reason | XML/working paper schema theo legal register/provider | `tt58.tax.return` + tax_method/version được xác minh |
| statutory_export | Official schema/version/encoding/signature rule, validator result, acknowledgement riêng | Export không là filed/accepted | `tt58.export.<form>`; chưa approved binding thì không xuất file tự xưng hợp lệ |

Mapping line là cấu hình typed có version, approval và fixtures; line có công thức không được trỏ raw SQL hoặc tự cộng cross-company. Mẫu không áp dụng theo pháp luật có thể N/A khi reference đã được xác minh; chức năng báo cáo nội bộ vẫn được nghiệm thu trong phạm vi tương ứng.

## 5. Golden fixtures — input và đáp án thiết kế

Tất cả số dưới đây **synthetic**, không thể hiện VAT/BH/tỷ giá thực của năm 2026. Currency VND minor unit0, half-up, cùng company/ledger/kỳ mở. Account nêu bằng role; instantiate theo từng profile binding. `VN-SYNTHETIC-v1` được dùng cho test engine, không phải TT58 hợp lệ production. Viết test khi coding, **chỉ chạy sau code complete toàn release** theo SEQ.

| Fixture / ID phủ | Input và expected entries | Expected reconciliation |
|---|---|---|
| VN-F01 / PUR-04, AP-01, INV-06, TAX-02 | Nhận10×100: Dr inventory_goods1000 / Cr grni1000. HĐ VAT synthetic10%: Dr grni1000 + Dr input_vat_recoverable100 / Cr trade_payable1100 | Stock10/value1000; GRNI0; AP1100; input VAT100. HĐ nguồn/retry lần2 không đổi tổng |
| VN-F02 / SAL-05/06/07, AR-01/02/03, INV-02 (tiếp F01) | Bán/giao4×200, VAT80: Dr AR880 / Cr revenue800 + output VAT80; Dr COGS400 / Cr stock400. Thu440: Dr bank440 / Cr AR440. Trả1: Dr sales_reduction200 + Dr output VAT20 / Cr AR220; Dr stock100 / Cr COGS100 | Stock7/value700; AR220; AP1100; bank440; net revenue600; COGS300; output VAT60/input100. Tổng tài sản ròng và liabilities/equity tie-out, không tự refund thêm tiền |
| VN-F03 / INT-11, FIN-07 (độc lập) | Import GL opening Dr bank5000 + inventory1000 + AR2000 / Cr AP1500 + capital6500. Import chi tiết AR2000/AP1500/stock10×100 **không sinh journal** | GL Dr=Cr8000; detail=control balances; OB-CLR không dùng. Retry cùng batch không nhân; sửa phải revision có audit/reconcile; mismatch chặn mở nghiệp vụ |
| VN-F04 / FIN-04/09, ALG-15 (độc lập) | Journal source USD Dr AR1.00 / Cr revenue_A0.50 + revenue_B0.50; rate synthetic1.005 VND/USD; round functional mỗi dòng: Dr AR1 / Cr revenue_A1 + revenue_B1, thêm Dr rounding_loss1 VND | Functional Dr=Cr2; source USD vẫn1.00=0.50+0.50; rounding line functional-only có provenance. Delta1 trong bound Q8, không nhân source amount hay dùng rate mới |
| VN-F05 / FIN-03, TAX-11; PAY-09 S2 (độc lập) | Lương gross10000: Dr expense10000 / Cr salary10000. BH DN synthetic2000: Dr expense2000 / Cr insurance2000. Khấu trừ NLĐ1000 và PIT500: Dr salary1500 / Cr insurance1000 + PIT500. Trảnet8500: Dr salary8500 / Cr bank8500 | Salary payable0; insurance payable3000; PIT500; expense12000; bank delta−8500. Input lương đã duyệt, không cần payroll engine M để hạch toán S1 |
| VN-F06 / FIN-17, CFG-07/11 (độc lập) | Chọn TT58 thiếu binding/source/approval; yêu cầu statutory export hoặc post bằng role chưa map | Domain error stable, không posted journal/file giả/auto-fallback; draft input còn nguyên. Đây là test fail-closed, không dùng nó thay positive statutory conformance |
| VN-F07 / AP-10, INV-06 (độc lập) | Mua hàng1000, input tax100 **không recoverable theo synthetic policy**: Dr inventory1100 / Cr AP1100. Xuất4/10: Dr COGS440 / Cr stock440 | Stock6/value660; VAT receivable0; AP1100. Áp dụng được khi regime/tax method thật cho phép; không tự suy đây là rule TT58 |

Đối với TT58, bộ test phải có cả (a) fixtures logic phía trên, (b) positive fixtures dùng số TK/form/rates đúng bản văn được xác minh, (c) đối chiếu form totals/XML, (d) ngày hiệu lực/regime change, (e) negative missing-binding. Phần (b)/(c) là release evidence còn phải thu; không được gọi (a)/(e) là đã nghiệm thu TT58.

## 6. Điều kiện trước phát hành và công việc đã phân định

Agent tự triển khai registry/role mapping/report formulas/fixtures/validation theo thiết kế, tiếp tục tìm bản gốc hợp pháp; không yêu cầu người dùng tự viết bảng. Localization/finance authority xác minh nguồn/điều khoản/CoA/forms/rates/retention và ký trước activation. Runtime verification đối chiếu golden cases sau code complete. Company/company admin không có quyền bỏ legal approval bằng config hoặc ủy quyền chung cho agent.

Nếu tới code-complete S1 mà profile TT58 bắt buộc chưa có positive statutory bindings/evidence, phải ghi đúng `implemented_tests_pending` hoặc blocker của capability/gate, tiếp tục hoàn thiện; không thu nhỏ S1, không pilot sai và không tự ghi accepted. Việc lập plan có thể hoàn tất với thiết kế/gate được mô tả đầy đủ; chưa có nguồn pháp lý thực là một dependency rõ ràng, không phải quyền bịa nội dung còn thiếu.
