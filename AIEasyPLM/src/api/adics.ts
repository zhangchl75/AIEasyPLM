import { http } from "@/utils/http";

export interface AdicsDto {
  id: number;
  dicName: string;
  dicClass: string;
  remark?: string;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }

export interface ColumnConfig { columnName: string; chName: string; isVisable: boolean; displayIndex: number; colWidth: number; isFix: boolean; }
export interface TableConfig { tableName: string; columns: ColumnConfig[]; }

export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/ADICS/table-config");
}
export function getAdicsList(params: { page?: number; pageSize?: number; dicClass?: string; keyword?: string }) {
  return http.get<ApiResponse<PagedResult<AdicsDto>>>("/api/ADICS", { params });
}
export function getAdicsClasses() {
  return http.get<ApiResponse<string[]>>("/api/ADICS/classes");
}
export function getAdics(id: number) {
  return http.get<ApiResponse<AdicsDto>>(`/api/ADICS/${id}`);
}
export function createAdics(data: AdicsDto) {
  return http.request<ApiResponse<AdicsDto>>("post", "/api/ADICS", { data });
}
export function updateAdics(id: number, data: AdicsDto) {
  return http.request<ApiResponse<AdicsDto>>("put", `/api/ADICS/${id}`, { data });
}
export function deleteAdics(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/ADICS/${id}`);
}
