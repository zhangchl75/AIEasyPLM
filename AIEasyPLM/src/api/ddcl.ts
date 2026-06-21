import { http } from "@/utils/http";

export interface DdclDto {
  fileClassCode: string;
  fileClassName?: string;
  fileTypeCode?: string;
  tmCode?: string;
  preVer?: string;
  startVer?: string;
  stepSize?: string;
  remark?: string;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }
export interface ColumnConfig { columnName: string; chName: string; isVisable: boolean; displayIndex: number; colWidth: number; isFix: boolean; }
export interface TableConfig { tableName: string; columns: ColumnConfig[]; }

export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/DDCL/table-config");
}
export function getDdclList(params: { page?: number; pageSize?: number; keyword?: string }) {
  return http.get<ApiResponse<PagedResult<DdclDto>>>("/api/DDCL", { params });
}
export function getDdcl(fileClassCode: string) {
  return http.get<ApiResponse<DdclDto>>(`/api/DDCL/${fileClassCode}`);
}
export function createDdcl(data: DdclDto) {
  return http.request<ApiResponse<DdclDto>>("post", "/api/DDCL", { data });
}
export function updateDdcl(fileClassCode: string, data: DdclDto) {
  return http.request<ApiResponse<DdclDto>>("put", `/api/DDCL/${fileClassCode}`, { data });
}
export function deleteDdcl(fileClassCode: string) {
  return http.request<ApiResponse<boolean>>("delete", `/api/DDCL/${fileClassCode}`);
}
