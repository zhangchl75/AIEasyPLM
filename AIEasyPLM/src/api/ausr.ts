import { http } from "@/utils/http";

// ACLN-driven column config
export interface ColumnConfig {
  columnName: string;
  chName: string;
  enName?: string;
  displayIndex: number;
  isVisable: boolean;
  isReadonly: boolean;
  colWidth: number;
  isFix: boolean;
  isNeed?: boolean;
  defaultValue?: string;
  isKey?: boolean;
  ruleDisplay: boolean;
  ruleNo?: number;
}

export interface TableConfig {
  tableName: string;
  columns: ColumnConfig[];
}

// AUSR user DTO
export interface AusrDto {
  account: string;
  accountName?: string;
  empNo?: string;
  userGroup?: string;
  userType?: string;
  isSSO?: string;
  isOnline?: boolean;
  createDate: string;
  creator: string;
  state?: string;
  pcname?: string;
  cardNo?: string;
  leastPwd?: string;
  longestPwd?: string;
  expiredDate?: string;
  firstPwd?: string;
}

export interface CreateUpdateAusrDto {
  account: string;
  accountName?: string;
  empNo?: string;
  pwd?: string;
  userGroup?: string;
  userType?: string;
  isSSO?: string;
  isOnline?: boolean;
  state?: string;
  pcname?: string;
  cardNo?: string;
  leastPwd?: string;
  longestPwd?: string;
  expiredDate?: string;
  firstPwd?: string;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface ApiResponse<T> {
  code: number;
  message: string;
  data: T;
  timestamp: number;
}

// ==================== API Functions ====================

/** Get table column configuration from ACLN */
export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/AUSR/table-config");
}

/** Get paginated user list */
export function getAusrList(params: { page?: number; pageSize?: number; keyword?: string }) {
  return http.get<ApiResponse<PagedResult<AusrDto>>>("/api/AUSR", { params });
}

/** Get single user */
export function getAusr(account: string) {
  return http.get<ApiResponse<AusrDto>>(`/api/AUSR/${account}`);
}

/** Create user */
export function createAusr(data: CreateUpdateAusrDto) {
  return http.request<ApiResponse<AusrDto>>("post", "/api/AUSR", { data });
}

/** Update user */
export function updateAusr(account: string, data: CreateUpdateAusrDto) {
  return http.request<ApiResponse<AusrDto>>("put", `/api/AUSR/${account}`, { data });
}

/** Delete user */
export function deleteAusr(account: string) {
  return http.request<ApiResponse<boolean>>("delete", `/api/AUSR/${account}`);
}
