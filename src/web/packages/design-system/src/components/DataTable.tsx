import {
  flexRender, getCoreRowModel, useReactTable,
  type ColumnDef, type SortingState, type OnChangeFn, type VisibilityState,
} from '@tanstack/react-table';
import { useVirtualizer } from '@tanstack/react-virtual';
import { ArrowDown, ArrowUp, ChevronsUpDown } from 'lucide-react';
import { useRef, type KeyboardEvent, type ReactNode } from 'react';
import { cn } from '../lib/cn';
import { useDsMessages } from '../lib/messages';
import { Button } from './Button';
import { EmptyState, ErrorState, LoadingState, type ProblemDetailsLike } from '../states/states';

export interface CursorPagingProps {
  /** Cursor của trang kế/trước từ server; null = hết. Không có tổng số dòng (cursor paging). */
  nextCursor: string | null;
  prevCursor?: string | null;
  onNext: (cursor: string) => void;
  onPrev?: (cursor: string) => void;
}

export interface DataTableProps<T> {
  columns: ColumnDef<T, unknown>[];
  rows: readonly T[];
  getRowId: (row: T) => string;
  caption: string;
  /** Server sort/filter: bảng không tự sắp xếp. */
  sorting?: SortingState;
  onSortingChange?: OnChangeFn<SortingState>;
  columnVisibility?: VisibilityState;
  paging?: CursorPagingProps;
  isLoading?: boolean;
  error?: ProblemDetailsLike | null;
  onRetry?: () => void;
  filtered?: boolean;
  emptyAction?: ReactNode;
  onRowActivate?: (row: T) => void;
  /** Chiều cao vùng cuộn; virtualize khi trang có nhiều dòng. */
  height?: number;
  className?: string;
}

/** TanStack Table (headless, manual sort/paging) + TanStack Virtual cho hàng. Row cao theo token density. */
export function DataTable<T>({
  columns, rows, getRowId, caption, sorting = [], onSortingChange, columnVisibility, paging,
  isLoading, error, onRetry, filtered, emptyAction, onRowActivate, height = 520, className,
}: DataTableProps<T>) {
  const m = useDsMessages();
  const scrollRef = useRef<HTMLDivElement>(null);
  // eslint-disable-next-line react-hooks/incompatible-library -- TanStack Table headless; không dùng React Compiler
  const table = useReactTable({
    data: rows as T[],
    columns,
    getRowId,
    getCoreRowModel: getCoreRowModel(),
    manualSorting: true,
    manualPagination: true,
    state: { sorting, columnVisibility: columnVisibility ?? {} },
    onSortingChange,
  });
  const tableRows = table.getRowModel().rows;
  const rowHeight = (() => {
    if (typeof document === 'undefined') return 44;
    const v = getComputedStyle(document.documentElement).getPropertyValue('--ds-row-height');
    const n = Number.parseInt(v, 10);
    return Number.isFinite(n) ? n : 44;
  })();
  const virtualizer = useVirtualizer({
    count: tableRows.length,
    getScrollElement: () => scrollRef.current,
    estimateSize: () => rowHeight,
    overscan: 8,
  });
  const items = virtualizer.getVirtualItems();
  const padTop = items.length ? (items[0]?.start ?? 0) : 0;
  const padBottom = items.length ? virtualizer.getTotalSize() - (items[items.length - 1]?.end ?? 0) : 0;
  const colCount = table.getVisibleLeafColumns().length;

  const onRowKey = (e: KeyboardEvent<HTMLTableRowElement>, index: number, row: T) => {
    if (e.nativeEvent.isComposing || e.nativeEvent.keyCode === 229) return;
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      const next = Math.min(Math.max(index + (e.key === 'ArrowDown' ? 1 : -1), 0), tableRows.length - 1);
      virtualizer.scrollToIndex(next);
      // Chờ virtualizer render hàng đích rồi mới focus để focus không mất khi virtualize.
      requestAnimationFrame(() => scrollRef.current?.querySelector<HTMLElement>(`[data-index="${next}"]`)?.focus());
    } else if (e.key === 'Enter' && onRowActivate) {
      onRowActivate(row);
    }
  };

  return (
    <div className={cn('rounded-surface border border-line bg-surface', className)}>
      {error ? <div className="p-3"><ErrorState problem={error} onRetry={onRetry} /></div> : null}
      <div ref={scrollRef} className="overflow-auto" style={{ maxHeight: height }}>
        <table className="w-full border-collapse text-sm" aria-rowcount={tableRows.length} aria-busy={isLoading || undefined}>
          <caption className="sr-only">{caption}</caption>
          <thead className="sticky top-0 z-10 bg-muted">
            {table.getHeaderGroups().map((hg) => (
              <tr key={hg.id}>
                {hg.headers.map((h) => {
                  const sorted = h.column.getIsSorted();
                  const meta = h.column.columnDef.meta as { numeric?: boolean } | undefined;
                  return (
                    <th
                      key={h.id}
                      scope="col"
                      aria-sort={sorted === 'asc' ? 'ascending' : sorted === 'desc' ? 'descending' : undefined}
                      className={cn('border-b border-line px-3 py-2 text-left text-xs font-medium text-fg-muted', meta?.numeric && 'text-right')}
                    >
                      {h.isPlaceholder ? null : h.column.getCanSort() ? (
                        <button
                          type="button"
                          className="inline-flex items-center gap-1 rounded-control hover:text-fg"
                          onClick={h.column.getToggleSortingHandler()}
                          title={sorted === 'asc' ? m.sortDescending : m.sortAscending}
                        >
                          {flexRender(h.column.columnDef.header, h.getContext())}
                          {sorted === 'asc' ? <ArrowUp className="size-3" aria-hidden /> : sorted === 'desc' ? <ArrowDown className="size-3" aria-hidden /> : <ChevronsUpDown className="size-3 opacity-50" aria-hidden />}
                        </button>
                      ) : (
                        flexRender(h.column.columnDef.header, h.getContext())
                      )}
                    </th>
                  );
                })}
              </tr>
            ))}
          </thead>
          <tbody>
            {padTop > 0 ? <tr aria-hidden style={{ height: padTop }}><td colSpan={colCount} /></tr> : null}
            {items.map((vi) => {
              const row = tableRows[vi.index];
              if (!row) return null;
              return (
                <tr
                  key={row.id}
                  data-index={vi.index}
                  tabIndex={0}
                  aria-rowindex={vi.index + 2}
                  style={{ height: rowHeight }}
                  className="border-b border-line hover:bg-muted focus-visible:bg-accent-soft"
                  onKeyDown={(e) => onRowKey(e, vi.index, row.original)}
                  onDoubleClick={onRowActivate ? () => onRowActivate(row.original) : undefined}
                >
                  {row.getVisibleCells().map((c) => {
                    const meta = c.column.columnDef.meta as { numeric?: boolean } | undefined;
                    return (
                      <td key={c.id} className={cn('px-3', meta?.numeric && 'ds-num')}>
                        {flexRender(c.column.columnDef.cell, c.getContext())}
                      </td>
                    );
                  })}
                </tr>
              );
            })}
            {padBottom > 0 ? <tr aria-hidden style={{ height: padBottom }}><td colSpan={colCount} /></tr> : null}
          </tbody>
        </table>
        {isLoading && tableRows.length === 0 ? <LoadingState /> : null}
        {!isLoading && !error && tableRows.length === 0 ? <EmptyState filtered={filtered} action={emptyAction} /> : null}
      </div>
      {paging ? (
        <div className="flex items-center justify-end gap-2 border-t border-line px-3 py-2">
          <Button
            disabled={!paging.onPrev || !paging.prevCursor}
            onClick={() => paging.prevCursor && paging.onPrev?.(paging.prevCursor)}
          >
            {m.prevPage}
          </Button>
          <Button disabled={!paging.nextCursor} onClick={() => paging.nextCursor && paging.onNext(paging.nextCursor)}>
            {m.nextPage}
          </Button>
        </div>
      ) : null}
    </div>
  );
}
