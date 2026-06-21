import { http } from "@/utils/http";

export interface PtaskDto {
  id?: number; pId?: number; taskCode?: string; taskName?: string;
  taskDesc?: string; taskClass?: string; taskLevel?: string;
  fromClass?: string; fromId?: string; objectCode?: string;
  productionCode?: string; deliverablePosition?: string;
  deliverableCalss?: string; sender?: string; senderDate?: string;
  receiver?: string; receivedDate?: string; toReporter?: string;
  lastReportDate?: string; processDesc?: string; state?: string;
  setStartDate?: string; setCompleteDate?: string;
  realyCompleteDate?: string; isComplete?: boolean;
  pdmFileId?: string; creator?: string; createDate?: string;
  wbs?: string; beforeTask?: number; afterTask?: number;
  manHour?: number; taskCost?: number; remark?: string;
  milestone?: string;
}

export interface PtaskrptDto {
  id?: number; taskId?: number; reportDesc?: string;
  reportProcess?: string; reportDate?: string; reporter?: string;
  toReporter?: string; isRead?: boolean; readDate?: string;
  isComplete?: boolean; creator?: string; createDate?: string;
  remark?: string;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }

export function getTableConfig() {
  return http.get<ApiResponse<any>>("/api/PTASK/table-config");
}
export function getPtaskList(params: { page?: number; pageSize?: number; keyword?: string; state?: string; isComplete?: boolean }) {
  return http.get<ApiResponse<PagedResult<PtaskDto>>>("/api/PTASK", { params });
}
export function getPtask(id: number) {
  return http.get<ApiResponse<PtaskDto>>(`/api/PTASK/${id}`);
}
export function createPtask(data: PtaskDto) {
  return http.request<ApiResponse<PtaskDto>>("post", "/api/PTASK", { data });
}
export function updatePtask(id: number, data: PtaskDto) {
  return http.request<ApiResponse<PtaskDto>>("put", `/api/PTASK/${id}`, { data });
}
export function deletePtask(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/PTASK/${id}`);
}
export function acceptPtask(id: number) {
  return http.request<ApiResponse<PtaskDto>>("put", `/api/PTASK/${id}/accept`);
}
export function getReports(taskId: number, params?: { page?: number; pageSize?: number }) {
  return http.get<ApiResponse<PagedResult<PtaskrptDto>>>(`/api/PTASK/${taskId}/reports`, { params });
}
export function createReport(taskId: number, data: PtaskrptDto) {
  return http.request<ApiResponse<PtaskrptDto>>("post", `/api/PTASK/${taskId}/reports`, { data });
}
