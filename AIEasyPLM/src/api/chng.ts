import { http } from "@/utils/http";

// DTOs
export interface ChngDto {
  id: number;
  changeCode?: string;
  changeName?: string;
  changeDesc?: string;
  changeCauseType?: string;
  changeType?: string;
  changeLevel?: string;
  changePerson?: string;
  dutyPerson?: string;
  startDate?: string;
  endDate?: string;
  changePosition?: string;
  flowCode?: string;
  state?: string;
  isComplete?: boolean;
  creator?: string;
  createDate?: string;
  remark?: string;
  changeResult?: string;
  dirCode?: string;
}

export interface ChngObjDto {
  id: number;
  chngId?: number;
  objectClass?: string;
  objectId?: string;
  objectVer?: string;
  objectDirId?: number;
  objectChangeDesc?: string;
  resultState?: string;
  creator?: string;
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

export interface TableConfig {
  tableName: string;
  columns: ColumnConfigDto[];
}

export interface ColumnConfigDto {
  columnName: string;
  chName: string;
  displayIndex: number;
  isVisable: boolean;
  isReadonly: boolean;
  isNotNull: boolean;
  colWidth: number;
  isFix: boolean;
  defaultValue?: string;
  ruleDisplay: boolean;
}

// CHNG CRUD
export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/CHNG/table-config");
}

export function getList(params: any) {
  return http.get<ApiResponse<PagedResult<ChngDto>>>("/api/CHNG", { params });
}

export function getById(id: number) {
  return http.get<ApiResponse<ChngDto>>(`/api/CHNG/${id}`);
}

export function create(data: any) {
  return http.request<ApiResponse<ChngDto>>("post", "/api/CHNG", { data });
}

export function update(id: number, data: any) {
  return http.request<ApiResponse<ChngDto>>("put", `/api/CHNG/${id}`, { data });
}

export function remove(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/CHNG/${id}`);
}

// CHNGOBJ 关联对象
export function getObjects(chngId: number) {
  return http.get<ApiResponse<{ items: ChngObjDto[] }>>(`/api/CHNG/${chngId}/objects`);
}

export function addObject(chngId: number, data: any) {
  return http.request<ApiResponse<ChngObjDto>>("post", `/api/CHNG/${chngId}/objects`, { data });
}

export function updateObject(chngId: number, objId: number, data: any) {
  return http.request<ApiResponse<ChngObjDto>>("put", `/api/CHNG/${chngId}/objects/${objId}`, { data });
}

export function removeObject(chngId: number, objId: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/CHNG/${chngId}/objects/${objId}`);
}

export function collectObjects(chngId: number, data: any[]) {
  return http.request<ApiResponse<{ added: number }>>("post", `/api/CHNG/${chngId}/collect-objects`, { data });
}

export function collectBom(chngId: number, data: any[]) {
  return http.request<ApiResponse<{ added: number }>>("post", `/api/CHNG/${chngId}/collect-bom`, { data });
}

export function collectRelated(chngId: number, data: any[]) {
  return http.request<ApiResponse<{ added: number }>>("post", `/api/CHNG/${chngId}/collect-related`, { data });
}

export function getChngObjTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/CHNG/chngobj-table-config");
}
