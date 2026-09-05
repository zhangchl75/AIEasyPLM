import { http } from "@/utils/http";

export interface ArolDto {
  roleCode: string;
  roleName: string;
  roleDesc?: string;
  roleGroup?: string;
  creator?: string;
  state?: string;
  rType?: string;
  createDate?: string;
  remark?: string;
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

export function getTableConfig() {
  return http.get<ApiResponse<{ columns: any[] }>>("/api/AROL/table-config");
}

export function getList(params: any) {
  return http.get<ApiResponse<PagedResult<ArolDto>>>("/api/AROL", { params });
}

export function getById(roleCode: string) {
  return http.get<ApiResponse<ArolDto>>(`/api/AROL/${encodeURIComponent(roleCode)}`);
}

export function create(data: any) {
  return http.request<ApiResponse<ArolDto>>("post", "/api/AROL", { data });
}

export function update(roleCode: string, data: any) {
  return http.request<ApiResponse<ArolDto>>("put", `/api/AROL/${encodeURIComponent(roleCode)}`, { data });
}

export function remove(roleCode: string) {
  return http.request<ApiResponse<boolean>>("delete", `/api/AROL/${encodeURIComponent(roleCode)}`);
}
