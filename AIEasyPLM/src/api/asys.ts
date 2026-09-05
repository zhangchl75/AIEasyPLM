import { http } from "@/utils/http";

export interface AsysDto {
  id: number;
  linesNo?: number;
  sortNo?: number;
  cateCode?: string;
  groupName?: string;
  fKey?: string;
  fKeyName?: string;
  fValue?: string;
  isRead?: boolean;
  isCheck?: boolean;
  fDesc?: string;
  isVisible?: boolean;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }

export interface ColumnConfig { columnName: string; chName: string; isVisable: boolean; displayIndex: number; colWidth: number; isFix: boolean; isReadonly?: boolean; isNotNull?: boolean; defaultValue?: string; }
export interface TableConfig { tableName: string; columns: ColumnConfig[]; }

export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/ASYS/table-config");
}
export function getAsysList(params: { page?: number; pageSize?: number; groupName?: string; keyword?: string }) {
  return http.get<ApiResponse<PagedResult<AsysDto>>>("/api/ASYS", { params });
}
export function getAsysGroups() {
  return http.get<ApiResponse<string[]>>("/api/ASYS/groups");
}
export function getAsys(id: number) {
  return http.get<ApiResponse<AsysDto>>(`/api/ASYS/${id}`);
}
export function createAsys(data: AsysDto) {
  return http.request<ApiResponse<AsysDto>>("post", "/api/ASYS", { data });
}
export function updateAsys(id: number, data: AsysDto) {
  return http.request<ApiResponse<AsysDto>>("put", `/api/ASYS/${id}`, { data });
}
export function deleteAsys(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/ASYS/${id}`);
}
