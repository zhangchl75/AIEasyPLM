import { http } from "@/utils/http";

// DTOs
export interface AmsgDto {
  id: number;
  msgType?: string;
  msgFrom?: string;
  msgToRange?: string;
  msgTitle?: string;
  msg?: string;
  msgLevel?: string;
  isSend?: boolean;
  sendDate?: string;
  isRead?: boolean;
  readDate?: string;
}

export interface ApiResponse<T> {
  code: number;
  message: string;
  data: T;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

// AMSG CRUD
export function getList(params: any) {
  return http.get<ApiResponse<PagedResult<AmsgDto>>>("/api/AMSG", { params });
}

export function getById(id: number) {
  return http.get<ApiResponse<AmsgDto>>(`/api/AMSG/${id}`);
}

export function create(data: Partial<AmsgDto>) {
  return http.request<ApiResponse<AmsgDto>>("post", "/api/AMSG", { data });
}

export function markAsRead(id: number) {
  return http.request<ApiResponse<AmsgDto>>("put", `/api/AMSG/${id}/read`);
}

export function remove(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/AMSG/${id}`);
}
