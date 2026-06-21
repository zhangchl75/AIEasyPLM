import { http } from "@/utils/http";

export interface HdepDto {
  depNo: string;
  depName?: string;
  state?: string;
  createTime?: string;
  creator?: string;
  pNo?: string;
  remark?: string;
  hierarchy?: string;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }
export interface ColumnConfig { columnName: string; chName: string; isVisable: boolean; displayIndex: number; colWidth: number; isFix: boolean; }
export interface TableConfig { tableName: string; columns: ColumnConfig[]; }

export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/HDEP/table-config");
}
export function getHdepList(params: { page?: number; pageSize?: number; keyword?: string }) {
  return http.get<ApiResponse<PagedResult<HdepDto>>>("/api/HDEP", { params });
}
export function getHdep(depNo: string) {
  return http.get<ApiResponse<HdepDto>>(`/api/HDEP/${depNo}`);
}
export function createHdep(data: HdepDto) {
  return http.request<ApiResponse<HdepDto>>("post", "/api/HDEP", { data });
}
export function updateHdep(depNo: string, data: HdepDto) {
  return http.request<ApiResponse<HdepDto>>("put", `/api/HDEP/${depNo}`, { data });
}
export function deleteHdep(depNo: string) {
  return http.request<ApiResponse<boolean>>("delete", `/api/HDEP/${depNo}`);
}
