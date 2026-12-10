import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const uuid = z.string().uuid();
const str = z.string();

const pl = z.object({ id: uuid, code: str, name: str, itemId: uuid, unitPrice: str, maxDiscountPct: str, currencyCode: str, effectiveFrom: str, effectiveTo: str.nullable(), status: str, createdBy: uuid, approvedBy: uuid.nullable(), version: int });
const qt = z.object({ id: uuid, quoteNo: str, customerPartyId: uuid, itemId: uuid, quantity: str, unitPrice: str, discountPct: str, taxRate: str, totalAmount: str, currencyCode: str, validUntil: str, revisionNo: int, status: str, createdBy: uuid, approvedBy: uuid.nullable(), version: int });
const soLine = z.object({ id: uuid, lineNo: int, itemId: uuid, uomId: uuid, baseUomId: uuid, conversionFactor: str, quantity: str, baseQuantity: str, deliveredQty: str, billedQty: str, unitPrice: str, discountPct: str, maxDiscountPct: str, taxRate: str, netAmount: str, taxAmount: str, totalAmount: str, deliveryDate: str, priceListId: uuid.nullable(), priceListVersion: int.nullable(), minorUnit: int });
const so = z.object({ id: uuid, orderNo: str, customerPartyId: uuid, itemId: uuid, quantity: str, deliveredQty: str, remainingQty: str, billedQty: str, unitPrice: str, discountPct: str, taxRate: str, totalAmount: str, currencyCode: str, orderDate: str, isConsignment: z.boolean(), revisionNo: int, status: str, createdBy: uuid, approvedBy: uuid.nullable(), version: int, lines: z.array(soLine), lastAmendedBy: uuid.nullable() });
const cc = z.object({ id: uuid, salesOrderId: uuid, customerPartyId: uuid, creditLimit: str, currentExposure: str, orderAmount: str, hasOverdue: z.boolean(), status: str, overrideReason: str.nullable(), overrideExpiresAt: str.nullable(), checkedBy: uuid, overrideBy: uuid.nullable(), version: int });
const del = z.object({ id: uuid, deliveryNo: str, salesOrderId: uuid, warehouseId: uuid, itemId: uuid, quantity: str, returnedQty: str, deliveryDate: str, controlTransferred: z.boolean(), status: str, createdBy: uuid, postedBy: uuid.nullable(), version: int });
const ireq = z.object({ id: uuid, requestRef: str, salesOrderId: uuid, deliveryId: uuid.nullable(), billableQty: str, billableAmount: str, currencyCode: str, status: str, createdBy: uuid, version: int });
const ret = z.object({ id: uuid, returnNo: str, deliveryId: uuid, warehouseId: uuid, itemId: uuid, quantity: str, reason: str, status: str, createdBy: uuid, approvedBy: uuid.nullable(), postedBy: uuid.nullable(), version: int });

export type PriceListDto = z.infer<typeof pl>;
export type SalesQuoteDto = z.infer<typeof qt>;
export type SalesOrderDto = z.infer<typeof so>;
export type CreditCheckDto = z.infer<typeof cc>;
export type SalesReturnDto = z.infer<typeof ret>;

async function dec<T>(r: ReturnType<typeof apiFetch<unknown>>, s: z.ZodType<T>): Promise<T> {
  try { return s.parse((await r).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const lst = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });
const post = <T>(u: string, v: number, k: string, s: z.ZodType<T>, body?: unknown) => dec(apiFetch(u, { method: 'POST', body, ifMatch: `"${v}"`, sideEffect: true, idempotencyKey: k }), s);

export const listPriceLists = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/price-lists`, { signal }), lst(pl));
export const approvePriceList = (c: string, x: PriceListDto, k: string) => post(`${c}/sales/price-lists/${x.id}/approve`, x.version, k, pl);
export const listSalesQuotes = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/quotes`, { signal }), lst(qt));
export const approveSalesQuote = (c: string, x: SalesQuoteDto, k: string) => post(`${c}/sales/quotes/${x.id}/approve`, x.version, k, qt);
export const listSalesOrders = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/orders`, { signal }), lst(so));
export const createSalesOrder = (c: string, body: Record<string, unknown>, k: string) => dec(apiFetch(`${c}/sales/orders`, { method: 'POST', body, sideEffect: true, idempotencyKey: k }), so);
export const approveSalesOrder = (c: string, x: SalesOrderDto, k: string) => post(`${c}/sales/orders/${x.id}/approve`, x.version, k, so);
export const listCreditChecks = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/credit-checks`, { signal }), lst(cc));
export const overrideCreditHold = (c: string, x: CreditCheckDto, reason: string, k: string) => post(`${c}/sales/credit-checks/${x.id}/override`, x.version, k, cc, { reason, validHours: 24 });
export const listSalesDeliveries = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/deliveries`, { signal }), lst(del));
export const listInvoiceRequests = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/invoice-requests`, { signal }), lst(ireq));
export const listSalesReturns = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/returns`, { signal }), lst(ret));
export const approveSalesReturn = (c: string, x: SalesReturnDto, k: string) => post(`${c}/sales/returns/${x.id}/approve`, x.version, k, ret);

export const getSalesOrder = (c: string, id: string, signal: AbortSignal) => dec(apiFetch(`${c}/sales/orders/${id}`, { signal }), so);
export const editSalesOrderLines = (c: string, id: string, version: number, lines: unknown[], k: string) => dec(apiFetch(`${c}/sales/orders/${id}/lines`, { method: 'PUT', body: { lines }, ifMatch: `"${version}"`, sideEffect: true, idempotencyKey: k }), so);
export const submitSalesOrder = (c: string, x: SalesOrderDto, k: string) => post(`${c}/sales/orders/${x.id}/submit`, x.version, k, so);
