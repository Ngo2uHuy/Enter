import { createContext, useContext, type ReactNode } from 'react';

export interface DsMessages {
  loading: string;
  retry: string;
  close: string;
  cancel: string;
  correlationId: string;
  emptyTitle: string;
  emptyDescription: string;
  noResults: string;
  errorTitle: string;
  conflictTitle: string;
  conflictDescription: string;
  conflictAction: string;
  pendingTitle: string;
  pendingDescription: string;
  pendingAction: string;
  deniedTitle: string;
  deniedDescription: string;
  prevPage: string;
  nextPage: string;
  pageSize: string;
  sortAscending: string;
  sortDescending: string;
  selectPlaceholder: string;
  required: string;
  status: Record<DocumentState, string>;
}

export const documentStates = [
  'draft', 'submitted', 'pending_approval', 'approved', 'rejected', 'on_hold',
  'posted', 'reversed', 'cancelled', 'failed', 'unknown',
] as const;
export type DocumentState = (typeof documentStates)[number];

export const dsMessagesVi: DsMessages = {
  loading: 'Đang tải…',
  retry: 'Thử lại',
  close: 'Đóng',
  cancel: 'Hủy',
  correlationId: 'Mã tham chiếu',
  emptyTitle: 'Chưa có dữ liệu',
  emptyDescription: 'Khi có bản ghi, chúng sẽ hiển thị ở đây.',
  noResults: 'Không có kết quả khớp bộ lọc.',
  errorTitle: 'Không tải được dữ liệu',
  conflictTitle: 'Bản ghi đã bị thay đổi',
  conflictDescription: 'Người khác vừa cập nhật bản ghi này. Tải lại để xem phiên bản mới nhất trước khi sửa tiếp.',
  conflictAction: 'Tải lại phiên bản mới',
  pendingTitle: 'Chưa xác nhận được kết quả',
  pendingDescription: 'Yêu cầu có thể đã được xử lý. Kiểm tra trạng thái trước khi gửi lại để tránh trùng.',
  pendingAction: 'Kiểm tra trạng thái',
  deniedTitle: 'Bạn chưa có quyền truy cập',
  deniedDescription: 'Liên hệ quản trị viên nếu bạn cần quyền xem nội dung này.',
  prevPage: 'Trang trước',
  nextPage: 'Trang sau',
  pageSize: 'Số dòng mỗi trang',
  sortAscending: 'Sắp xếp tăng dần',
  sortDescending: 'Sắp xếp giảm dần',
  selectPlaceholder: 'Chọn…',
  required: 'bắt buộc',
  status: {
    draft: 'Nháp', submitted: 'Đã gửi', pending_approval: 'Chờ duyệt', approved: 'Đã duyệt',
    rejected: 'Từ chối', on_hold: 'Tạm giữ', posted: 'Đã ghi sổ', reversed: 'Đã đảo',
    cancelled: 'Đã hủy', failed: 'Lỗi', unknown: 'Chưa rõ',
  },
};

export const dsMessagesEn: DsMessages = {
  loading: 'Loading…',
  retry: 'Retry',
  close: 'Close',
  cancel: 'Cancel',
  correlationId: 'Reference',
  emptyTitle: 'No data yet',
  emptyDescription: 'Records will appear here once they exist.',
  noResults: 'No results match the filters.',
  errorTitle: 'Could not load data',
  conflictTitle: 'This record has changed',
  conflictDescription: 'Someone else just updated it. Reload to see the latest version before editing further.',
  conflictAction: 'Reload latest version',
  pendingTitle: 'Outcome not confirmed',
  pendingDescription: 'The request may have been processed. Check its status before sending again to avoid duplicates.',
  pendingAction: 'Check status',
  deniedTitle: 'You do not have access',
  deniedDescription: 'Contact an administrator if you need access to this content.',
  prevPage: 'Previous page',
  nextPage: 'Next page',
  pageSize: 'Rows per page',
  sortAscending: 'Sort ascending',
  sortDescending: 'Sort descending',
  selectPlaceholder: 'Select…',
  required: 'required',
  status: {
    draft: 'Draft', submitted: 'Submitted', pending_approval: 'Pending approval', approved: 'Approved',
    rejected: 'Rejected', on_hold: 'On hold', posted: 'Posted', reversed: 'Reversed',
    cancelled: 'Cancelled', failed: 'Failed', unknown: 'Unknown',
  },
};

const MessagesContext = createContext<DsMessages>(dsMessagesVi);

export function DsMessagesProvider({ messages, children }: { messages: DsMessages; children: ReactNode }) {
  return <MessagesContext.Provider value={messages}>{children}</MessagesContext.Provider>;
}
export const useDsMessages = () => useContext(MessagesContext);
