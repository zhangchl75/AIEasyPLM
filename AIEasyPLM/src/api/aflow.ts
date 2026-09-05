import { http } from "@/utils/http";

// DTOs
export interface AflowDto {
  id: number;
  flowName?: string;
  flowCode?: string;
  flowDesc?: string;
  flowClass?: string;
  flowForm?: string;
  templeteState?: string;
  isTemplete?: boolean;
  isPublic?: boolean;
  isHaveObject?: boolean;
  flowState?: string;
  objectClass?: string;
  objectId?: string;
  creator?: string;
  createDate?: string;
  updator?: string;
  updateDate?: string;
  remark?: string;
}

export interface AflownDto {
  id: number;
  flowId?: number;
  fNodeNo?: number;
  fNodeName?: string;
  checker?: string;
  checkRole?: string;
  realyChecker?: string;
  isCanSelect?: boolean;
  checkerResult?: string;
  checkerDesc?: string;
  checkDate?: string;
  haveTask?: boolean;
  fNodeEvent?: string;
  fNodeTask?: number;
  fNodeState?: string;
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
  id: string;
  columnname: string;
  chname: string;
  isvisable: boolean;
  displayindex: number;
  colwidth: number;
  isfix: boolean;
  isreadonly: boolean;
  isNotNull?: boolean;
  defaultValue?: string;
}

// AFLOW CRUD
export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/AFLOW/table-config");
}

export function getList(params: any) {
  return http.get<ApiResponse<PagedResult<AflowDto>>>("/api/AFLOW", { params });
}

export function getById(id: number) {
  return http.get<ApiResponse<AflowDto>>(`/api/AFLOW/${id}`);
}

export function create(data: any) {
  return http.request<ApiResponse<AflowDto>>("post", "/api/AFLOW", { data });
}

export function update(id: number, data: any) {
  return http.request<ApiResponse<AflowDto>>("put", `/api/AFLOW/${id}`, { data });
}

export function remove(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/AFLOW/${id}`);
}

// AFLOWN 节点管理
export function getNodes(flowId: number) {
  return http.get<ApiResponse<AflownDto[]>>(`/api/AFLOW/${flowId}/nodes`);
}

export function createNode(flowId: number, data: any) {
  return http.request<ApiResponse<AflownDto>>("post", `/api/AFLOW/${flowId}/nodes`, { data });
}

export function updateNode(flowId: number, nodeId: number, data: any) {
  return http.request<ApiResponse<AflownDto>>("put", `/api/AFLOW/${flowId}/nodes/${nodeId}`, { data });
}

export function deleteNode(flowId: number, nodeId: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/AFLOW/${flowId}/nodes/${nodeId}`);
}

export function reorderNodes(flowId: number, nodeIds: number[]) {
  return http.request<ApiResponse<boolean>>("put", `/api/AFLOW/${flowId}/nodes/reorder`, { data: nodeIds });
}

export function publish(flowId: number, isPublic: boolean) {
  return http.request<ApiResponse<boolean>>("put", `/api/AFLOW/${flowId}/publish`, { data: { isPublic } });
}
