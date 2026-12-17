import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const uuid = z.string().uuid();
const str = z.string();

const req = z.object({ id: uuid, requisitionNo: str, costCenterCode: str, itemId: uuid, quantity: str, estimatedAmount: str, currencyCode: str, reason: str, status: str, createdBy: uuid, approvedBy: uuid.nullable(), version: int });
const poLine = z.object({ id: uuid, lineNo: int, itemId: uuid, itemCode: str, itemName: str, baseUomId: uuid, baseUomCode: str,
  quantityScale: int, quantity: str, receivedQty: str, unitPrice: str, totalAmount: str, deliveryDate: str, referenced: z.boolean(), minorUnit: int });
const po = z.object({ id: uuid, poNo: str, supplierPartyId: uuid, itemId: uuid, quantity: str, receivedQty: str, unitPrice: str, totalAmount: str, tolerancePct: str, currencyCode: str, orderDate: str, revisionNo: int, status: str, createdBy: uuid, approvedBy: uuid.nullable(), version: int, lines: z.array(poLine).max(100) });
const gr = z.object({ id: uuid, receiptNo: str, poId: uuid, warehouseId: uuid, itemId: uuid, quantity: str, returnedQty: str, unitCost: str, receiptDate: str, status: str, createdBy: uuid, postedBy: uuid.nullable(), version: int,
  uomId: uuid.nullable(), baseUomId: uuid.nullable(), receivedQuantity: str.nullable(), conversionFactor: str.nullable(), quantityScale: int.nullable(), baseQuantityScale: int.nullable(), uomPolicyVersion: str.nullable(), poLineId: uuid.nullable(),
  receiptDocumentId: uuid.nullable(), documentLineNo: int.nullable(), functionalAmount: str.nullable(), inventoryAccountId: uuid.nullable(), grniAccountId: uuid.nullable(), accountPolicyVersion: str.nullable(),
  itemCode: str.nullable(), itemName: str.nullable(), uomCode: str.nullable(), baseUomCode: str.nullable() });
const receiptUom = z.object({ uomId: uuid, uomCode: str, baseUomId: uuid, baseUomCode: str, conversionFactor: str, quantityScale: int, baseQuantityScale: int, policyVersion: str });
const receiptOptions = z.object({ order: po, itemCode: str, itemName: str, minorUnit: int, uoms: z.array(receiptUom), line: poLine.nullable() });
const receiptPreview = z.object({ poId: uuid, poVersion: int, uom: receiptUom, receivedQuantity: str, baseQuantity: str,
  remainingQuantity: str, maximumQuantity: str, afterReceiptQuantity: str, isPartial: z.boolean(), exceedsOrdered: z.boolean(), exceedsTolerance: z.boolean(), estimatedAmount: str, currencyCode: str, poLineId: uuid.nullable() });
const receiptDocumentOptions = z.object({ order: po, sources: z.array(z.object({ poLineId: uuid.nullable(), itemCode: str, itemName: str, minorUnit: int, uoms: z.array(receiptUom) })) });
const receiptDocumentPreview = z.object({ poId: uuid, poVersion: int, warehouseId: uuid, receiptDate: str, currencyCode: str, estimatedAmount: str, lines: z.array(receiptPreview).min(1).max(100) });
const receiptDocument = z.object({ id: uuid, receiptNo: str, poId: uuid, warehouseId: uuid, receiptDate: str, currencyCode: str, totalAmount: str,
  ledgerId: uuid, functionalCurrency: str, functionalScale: int, functionalAmount: str, policyVersion: str, status: str, createdBy: uuid,
  postedBy: uuid.nullable(), version: int, journalId: uuid.nullable(), lines: z.array(gr).min(1).max(100) });
const mat = z.object({ id: uuid, poId: uuid, receiptId: uuid.nullable(), supplierInvoiceId: uuid, matchMode: str, poAmount: str, receiptQty: str, invoiceQty: str, invoiceAmount: str, qtyVariance: str, priceVariance: str, status: str, exceptionReason: str.nullable(), matchedBy: uuid, approvedBy: uuid.nullable(), version: int, poLineId: uuid.nullable() });
const ret = z.object({ id: uuid, returnNo: str, receiptId: uuid, warehouseId: uuid, itemId: uuid, quantity: str, reason: str, status: str, createdBy: uuid, approvedBy: uuid.nullable(), postedBy: uuid.nullable(), version: int });

export type PurchaseRequisitionDto = z.infer<typeof req>;
export type PurchaseOrderDto = z.infer<typeof po>;
export type InvoiceMatchDto = z.infer<typeof mat>;
export type PurchaseReturnDto = z.infer<typeof ret>;
export type PurchaseOrderLineInput = { id?: string; itemId: string; quantity: string; unitPrice: string; deliveryDate: string };
export type ReceiptPreviewRequest = { poId: string; uomId: string; quantity: string; receiptDate: string; poVersion: number; poLineId: string | null };
export type PostGoodsReceiptRequest = { receiptNo: string; poId: string; warehouseId: string; quantity: string; receiptDate: string; uomId: string; expectedPoVersion: number; expectedUomPolicy: string; poLineId: string | null };
export type ReceiptDocumentLineInput = { poLineId: string | null; uomId: string; quantity: string; expectedUomPolicy?: string };
export type ReceiptDocumentPreviewRequest = { poId: string; warehouseId: string; receiptDate: string; poVersion: number; lines: ReceiptDocumentLineInput[] };
export type PostReceiptDocumentRequest = { receiptNo: string; poId: string; warehouseId: string; receiptDate: string; expectedPoVersion: number; lines: ReceiptDocumentLineInput[] };
export type ReceiptDocumentDto = z.infer<typeof receiptDocument>;

async function dec<T>(r: ReturnType<typeof apiFetch<unknown>>, s: z.ZodType<T>): Promise<T> {
  try { return s.parse((await r).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const lst = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });
const post = <T>(u: string, v: number, k: string, s: z.ZodType<T>, body?: unknown) => dec(apiFetch(u, { method: 'POST', body, ifMatch: `"${v}"`, sideEffect: true, idempotencyKey: k }), s);

export const listRequisitions = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/requisitions`, { signal }), lst(req));
export const approveRequisition = (c: string, x: PurchaseRequisitionDto, k: string) => post(`${c}/purchasing/requisitions/${x.id}/approve`, x.version, k, req);
export const listPurchaseOrders = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/orders`, { signal }), lst(po));
export const getPurchaseOrder = (c: string, id: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/orders/${id}`, { signal }), po);
export const createPurchaseOrder = (c: string, body: Record<string, unknown>, k: string) => dec(apiFetch(`${c}/purchasing/orders`, { method: 'POST', body, sideEffect: true, idempotencyKey: k }), po);
export const amendPurchaseOrderLines = (c: string, x: PurchaseOrderDto, lines: PurchaseOrderLineInput[], k: string) => post(`${c}/purchasing/orders/${x.id}/lines`, x.version, k, po, { lines });
export const listReceivablePurchaseOrders = (c: string, search: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/orders/receivable?search=${encodeURIComponent(search)}&limit=100`, { signal }), lst(po));
export const getReceiptOptions = (c: string, id: string, signal: AbortSignal, poLineId?: string) => dec(apiFetch(`${c}/purchasing/orders/${id}/receipt-options`, { signal, query: { poLineId } }), receiptOptions);
export const getReceiptDocumentOptions = (c: string, id: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/orders/${id}/receipt-document-options`, { signal }), receiptDocumentOptions);
export const previewReceiptDocument = (c: string, body: ReceiptDocumentPreviewRequest) => dec(apiFetch(`${c}/purchasing/receipt-documents/preview`, { method: 'POST', body }), receiptDocumentPreview);
export const postReceiptDocument = (c: string, body: PostReceiptDocumentRequest, k: string) => dec(apiFetch(`${c}/purchasing/receipt-documents`, { method: 'POST', body, sideEffect: true, idempotencyKey: k }), receiptDocument);
export const listReceiptDocuments = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/receipt-documents`, { signal }), lst(receiptDocument));
export const getReceiptDocument = (c: string, id: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/receipt-documents/${id}`, { signal }), receiptDocument);
export const previewGoodsReceipt = (c: string, body: ReceiptPreviewRequest) => dec(apiFetch(`${c}/purchasing/receipts/preview`, { method: 'POST', body }), receiptPreview);
export const approvePurchaseOrder = (c: string, x: PurchaseOrderDto, k: string) => post(`${c}/purchasing/orders/${x.id}/approve`, x.version, k, po);
export const listGoodsReceipts = (c: string, signal: AbortSignal, standalone = false) => dec(apiFetch(`${c}/purchasing/receipts`, { signal, query: { standalone } }), lst(gr));
export const postGoodsReceipt = (c: string, body: Record<string, unknown>, k: string) => dec(apiFetch(`${c}/purchasing/receipts`, { method: 'POST', body, sideEffect: true, idempotencyKey: k }), gr);
export const listInvoiceMatches = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/matches`, { signal }), lst(mat));
export const matchSupplierInvoice = (c: string, body: Record<string, unknown>, k: string) => dec(apiFetch(`${c}/purchasing/matches`, { method: 'POST', body, sideEffect: true, idempotencyKey: k }), mat);
export const approveMatchException = (c: string, x: InvoiceMatchDto, reason: string, k: string) => post(`${c}/purchasing/matches/${x.id}/approve-exception`, x.version, k, mat, { reason });
export const listPurchaseReturns = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/purchasing/returns`, { signal }), lst(ret));
export const approvePurchaseReturn = (c: string, x: PurchaseReturnDto, k: string) => post(`${c}/purchasing/returns/${x.id}/approve`, x.version, k, ret);
