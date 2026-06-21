import { http } from "@/utils/http";

export interface PddirDto {
  id: number;
  dirCode?: string;
  dirName: string;
  description?: string;
  pId?: number;
  folderType?: string;
  createDate?: string;
  creator?: string;
  updateDate?: string;
  updator?: string;
  owner?: string;
  isSystem?: boolean;
  remark?: string;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }

export function getTableConfig() {
  return http.get<ApiResponse<{ columns: any[] }>>("/api/PDDIR/table-config");
}
export function getPddirList(params: { page?: number; pageSize?: number; keyword?: string }) {
  return http.get<ApiResponse<PagedResult<PddirDto>>>("/api/PDDIR", { params });
}
export function getPddir(id: number) {
  return http.get<ApiResponse<PddirDto>>(`/api/PDDIR/${id}`);
}
export function createPddir(data: PddirDto) {
  return http.request<ApiResponse<PddirDto>>("post", "/api/PDDIR", { data });
}
export function updatePddir(id: number, data: PddirDto) {
  return http.request<ApiResponse<PddirDto>>("put", `/api/PDDIR/${id}`, { data });
}
export function deletePddir(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/PDDIR/${id}`);
}
