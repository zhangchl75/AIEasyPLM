import { http } from "@/utils/http";

export interface HempDto {
  empNo: string;
  empName?: string;
  enName?: string;
  sex?: string;
  depNo?: string;
  leader?: string;
  birthOfPlace?: string;
  dateOfBirth?: string;
  originPlace?: string;
  isMarried?: string;
  houseType?: string;
  houseHold?: string;
  nationCode?: string;
  faithCode?: string;
  postCode?: string;
  postLevel?: string;
  duteCode?: string;
  soSeNo?: string;
  health?: string;
  recruit?: string;
  bankCode?: string;
  bankAccount?: string;
  specialty?: string;
  state?: string;
  workDate?: string;
  inDate?: string;
  outDate?: string;
  retireDate?: string;
  createDate?: string;
  creator?: string;
  idCard?: string;
  jobsKind?: string;
  remark?: string;
}

export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }
export interface ApiResponse<T> { code: number; message: string; data: T; }
export interface ColumnConfig { columnName: string; chName: string; isVisable: boolean; displayIndex: number; colWidth: number; isFix: boolean; ruleDisplay?: boolean; }
export interface TableConfig { tableName: string; columns: ColumnConfig[]; }

export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/HEMP/table-config");
}
export function getHempList(params: { page?: number; pageSize?: number; keyword?: string; depNo?: string }) {
  return http.get<ApiResponse<PagedResult<HempDto>>>("/api/HEMP", { params });
}
export function getHemp(empNo: string) {
  return http.get<ApiResponse<HempDto>>(`/api/HEMP/${empNo}`);
}
export function createHemp(data: HempDto) {
  return http.request<ApiResponse<HempDto>>("post", "/api/HEMP", { data });
}
export function updateHemp(empNo: string, data: HempDto) {
  return http.request<ApiResponse<HempDto>>("put", `/api/HEMP/${empNo}`, { data });
}
export function deleteHemp(empNo: string) {
  return http.request<ApiResponse<boolean>>("delete", `/api/HEMP/${empNo}`);
}
