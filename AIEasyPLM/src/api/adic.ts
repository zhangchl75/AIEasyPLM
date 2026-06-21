import { http } from "@/utils/http";

export interface AdicDto {
  dicCode: string;
  dicName?: string;
  shortCode?: string;
  enName?: string;
  isDefault?: boolean;
  dicClass?: string;
  dicClassName?: string;
  isUse?: boolean;
  remark?: string;
  isSystem?: boolean;
  linesNo?: string;
  remarks?: string;
  backColor?: string;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }

export interface ColumnConfig { columnName: string; chName: string; isVisable: boolean; displayIndex: number; colWidth: number; isFix: boolean; }
export interface TableConfig { tableName: string; columns: ColumnConfig[]; }

export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/ADIC/table-config");
}
export function getAdicList(params: { page?: number; pageSize?: number; dicClass?: string; keyword?: string }) {
  return http.get<ApiResponse<PagedResult<AdicDto>>>("/api/ADIC", { params });
}
export function getAdicClasses() {
  return http.get<ApiResponse<string[]>>("/api/ADIC/classes");
}
export function getAdic(dicCode: string) {
  return http.get<ApiResponse<AdicDto>>(`/api/ADIC/${dicCode}`);
}
export function createAdic(data: AdicDto) {
  return http.request<ApiResponse<AdicDto>>("post", "/api/ADIC", { data });
}
export function updateAdic(dicCode: string, data: AdicDto) {
  return http.request<ApiResponse<AdicDto>>("put", `/api/ADIC/${dicCode}`, { data });
}
export function deleteAdic(dicCode: string) {
  return http.request<ApiResponse<boolean>>("delete", `/api/ADIC/${dicCode}`);
}
