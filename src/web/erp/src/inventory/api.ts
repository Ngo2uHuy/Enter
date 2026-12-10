import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const uuid = z.string().uuid();
const str = z.string();

const balance = z.object({ warehouseId: uuid, itemId: uuid, onHandQty: str, reservedQty: str, availableQty: str, inTransitQty: str, totalValue: str.nullable(), movingAvgCost: str.nullable(), currencyCode: str, version: int });
const movement = z.object({ id: uuid, postingDate: str, seq: int, warehouseId: uuid, itemId: uuid, movementType: str, direction: str, quantity: str, unitCost: str, totalCost: str, currencyCode: str, sourceType: str, sourceId: uuid, sourceLineNo: int, lotSerialRef: str.nullable(), reversalOfId: uuid.nullable() });
const transfer = z.object({ id: uuid, transferNo: str, fromWarehouseId: uuid, toWarehouseId: uuid, itemId: uuid, quantity: str, unitCost: str, transferDate: str, status: str, createdBy: uuid, shippedBy: uuid.nullable(), receivedBy: uuid.nullable(), version: int });
const adjustment = z.object({ id: uuid, warehouseId: uuid, itemId: uuid, adjustmentDate: str, quantityDelta: str, unitCost: str, valueDelta: str, reasonCode: str, reason: str, status: str, journalId: uuid.nullable(), createdBy: uuid, approvedBy: uuid.nullable(), postedBy: uuid.nullable(), version: int });
const count = z.object({ id: uuid, warehouseId: uuid, itemId: uuid, countDate: str, freezeAt: str.nullable(), systemQty: str, countedQty: str.nullable(), varianceQty: str.nullable(), unitCost: str, status: str, createdBy: uuid, countedBy: uuid.nullable(), approvedBy: uuid.nullable(), postedBy: uuid.nullable(), version: int });
const costPolicy = z.object({ id: uuid, code: str, itemGroup: str, costingMethod: str, allowNegativeStock: z.boolean(), effectiveFrom: str, status: str, createdBy: uuid, approvedBy: uuid.nullable(), version: int });
const costRun = z.object({ id: uuid, periodKey: str, costingMethod: str, runKind: str, adjustmentDelta: str, status: str, journalId: uuid.nullable(), version: int });
const transferDoc = z.object({ id: uuid, transferId: uuid, seriesCode: str, documentNo: str.nullable(), requestRef: str, transportInfo: str, status: str, createdBy: uuid, issuedBy: uuid.nullable(), version: int });

export type StockTransferDto = z.infer<typeof transfer>;
export type StockAdjustmentDto = z.infer<typeof adjustment>;
export type PhysicalCountDto = z.infer<typeof count>;
export type CostBookPolicyDto = z.infer<typeof costPolicy>;

async function dec<T>(req: ReturnType<typeof apiFetch<unknown>>, s: z.ZodType<T>): Promise<T> {
  try { return s.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const lst = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });
const post = <T>(u: string, v: number, k: string, s: z.ZodType<T>) => dec(apiFetch(u, { method: 'POST', ifMatch: `"${v}"`, sideEffect: true, idempotencyKey: k }), s);

export const listStockBalances = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/stock`, { signal }), lst(balance));
export const listStockMovements = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/movements`, { signal }), lst(movement));
export const listStockTransfers = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/transfers`, { signal }), lst(transfer));
export const shipStockTransfer = (c: string, x: StockTransferDto, k: string) => post(`${c}/inventory/transfers/${x.id}/ship`, x.version, k, transfer);
export const receiveStockTransfer = (c: string, x: StockTransferDto, k: string) => post(`${c}/inventory/transfers/${x.id}/receive`, x.version, k, transfer);
export const listStockAdjustments = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/adjustments`, { signal }), lst(adjustment));
export const approveStockAdjustment = (c: string, x: StockAdjustmentDto, k: string) => post(`${c}/inventory/adjustments/${x.id}/approve`, x.version, k, adjustment);
export const postStockAdjustment = (c: string, x: StockAdjustmentDto, k: string) => post(`${c}/inventory/adjustments/${x.id}/post`, x.version, k, adjustment);
export const listPhysicalCounts = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/counts`, { signal }), lst(count));
export const approvePhysicalCount = (c: string, x: PhysicalCountDto, k: string) => post(`${c}/inventory/counts/${x.id}/approve`, x.version, k, count);
export const postPhysicalCount = (c: string, x: PhysicalCountDto, k: string) => post(`${c}/inventory/counts/${x.id}/post`, x.version, k, count);
export const listCostPolicies = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/costing/policies`, { signal }), lst(costPolicy));
export const approveCostPolicy = (c: string, x: CostBookPolicyDto, k: string) => post(`${c}/inventory/costing/policies/${x.id}/approve`, x.version, k, costPolicy);
export const listCostRuns = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/costing/runs`, { signal }), lst(costRun));
export const listTransferDocs = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/inventory/transfer-docs`, { signal }), lst(transferDoc));
