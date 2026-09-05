import { http } from "@/utils/http";

// DTOs
export interface ProjDto {
  id: number;
  projectCode?: string;
  projectName?: string;
  projectDesc?: string;
  projectPreson?: string;
  projectLevel?: string;
  projectRisk?: string;
  projectClass?: string;
  projectSchedule?: string;
  state?: string;
  flowCode?: string;
  projectCost?: number;
  manHour?: number;
  planStartDate?: string;
  planCompleteDate?: string;
  realyCompleteDate?: string;
  isColse?: boolean;
  fromObject?: string;
  fromId?: string;
  createDate?: string;
  creator?: string;
  updateDate?: string;
  updator?: string;
  remark?: string;
}

export interface ProjObjDto {
  id: number;
  projId: number;
  objectClass?: string;
  objectId?: string;
  objectVer?: string;
  objectDirId?: number;
  objectDesc?: string;
  resultState?: string;
  creator?: string;
  createDate?: string;
  remark?: string;
  // 关联查询字段
  objectCode?: string;
  objectName?: string;
  objectType?: string;
  objectDirCode?: string;
  owner?: string;
  lastVersion?: string;
  updateDate?: string;
  updator?: string;
  checkoutStatus?: boolean;
  state?: string;
}

export interface ProjTeamDto {
  id: number;
  projId: number;
  account?: string;
  projectRole?: string;
  createDate?: string;
  creator?: string;
  remak?: string;
  accountName?: string;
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

// PROJ CRUD
export function getTableConfig() {
  return http.get<ApiResponse<TableConfig>>("/api/PROJ/table-config");
}

export function getList(params: any) {
  return http.get<ApiResponse<PagedResult<ProjDto>>>("/api/PROJ", { params });
}

export function getById(id: number) {
  return http.get<ApiResponse<ProjDto>>(`/api/PROJ/${id}`);
}

export function create(data: any) {
  return http.request<ApiResponse<ProjDto>>("post", "/api/PROJ", { data });
}

export function update(id: number, data: any) {
  return http.request<ApiResponse<ProjDto>>("put", `/api/PROJ/${id}`, { data });
}

export function remove(id: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/PROJ/${id}`);
}

// PROJOBJ 关联对象
export function getObjects(projId: number) {
  return http.get<ApiResponse<{ items: ProjObjDto[]; total: number }>>(`/api/PROJ/${projId}/objects`);
}

export function addObject(projId: number, data: any) {
  return http.request<ApiResponse<ProjObjDto>>("post", `/api/PROJ/${projId}/objects`, { data });
}

export function updateObject(projId: number, objId: number, data: any) {
  return http.request<ApiResponse<ProjObjDto>>("put", `/api/PROJ/${projId}/objects/${objId}`, { data });
}

export function removeObject(projId: number, objId: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/PROJ/${projId}/objects/${objId}`);
}

// PROJTEAM 团队成员
export function getTeam(projId: number) {
  return http.get<ApiResponse<{ items: ProjTeamDto[] }>>(`/api/PROJ/${projId}/team`);
}

export function addTeamMember(projId: number, data: any) {
  return http.request<ApiResponse<ProjTeamDto>>("post", `/api/PROJ/${projId}/team`, { data });
}

export function updateTeamMember(projId: number, memberId: number, data: any) {
  return http.request<ApiResponse<ProjTeamDto>>("put", `/api/PROJ/${projId}/team/${memberId}`, { data });
}

export function removeTeamMember(projId: number, memberId: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/PROJ/${projId}/team/${memberId}`);
}

// 审批流
export function getFlow(projId: number) {
  return http.get<ApiResponse<any>>(`/api/PROJ/${projId}/flow`);
}

export function getFlowTemplates() {
  return http.get<ApiResponse<{ items: any[] }>>("/api/PROJ/flow-templates");
}

export function getSigningUsers() {
  return http.get<ApiResponse<{ items: any[] }>>("/api/PROJ/signing-users");
}

export function startFlow(projId: number, flowTemplateId: number) {
  return http.request<ApiResponse<any>>("post", `/api/PROJ/${projId}/start-flow`, { data: { flowTemplateId } });
}

export function submitFlow(projId: number) {
  return http.request<ApiResponse<any>>("post", `/api/PROJ/${projId}/submit-flow`);
}

export function signNode(projId: number, data: { nodeId: number; result?: string; desc?: string }) {
  return http.request<ApiResponse<any>>("post", `/api/PROJ/${projId}/sign-node`, { data });
}

export function revokeSign(projId: number, data: { nodeId: number }) {
  return http.request<ApiResponse<any>>("post", `/api/PROJ/${projId}/revoke-sign`, { data });
}

export function deleteFlow(projId: number) {
  return http.request<ApiResponse<any>>("delete", `/api/PROJ/${projId}/flow`);
}

// 任务管理
export interface TaskDto {
  id: number;
  pId?: number;
  taskCode?: string;
  taskName?: string;
  taskDesc?: string;
  taskClass?: string;
  taskLevel?: string;
  fromClass?: string;
  fromId?: string;
  sender?: string;
  senderDate?: string;
  receiver?: string;
  receivedDate?: string;
  toReporter?: string;
  processDesc?: string;
  state?: string;
  setStartDate?: string;
  setCompleteDate?: string;
  realyCompleteDate?: string;
  isComplete?: boolean;
  creator?: string;
  createDate?: string;
  wbs?: string;
  beforeTask?: number;
  afterTask?: number;
  manHour?: number;
  taskCost?: number;
  remark?: string;
  milestone?: string;
}

export function getTasks(projId: number) {
  return http.get<ApiResponse<{ items: TaskDto[] }>>(`/api/PROJ/${projId}/tasks`);
}

export function createTask(projId: number, data: any) {
  return http.request<ApiResponse<TaskDto>>("post", `/api/PROJ/${projId}/tasks`, { data });
}

export function updateTask(projId: number, taskId: number, data: any) {
  return http.request<ApiResponse<TaskDto>>("put", `/api/PROJ/${projId}/tasks/${taskId}`, { data });
}

export function deleteTask(projId: number, taskId: number) {
  return http.request<ApiResponse<boolean>>("delete", `/api/PROJ/${projId}/tasks/${taskId}`);
}

// 任务工作量统计
export interface TaskWorkloadDto {
  account: string;
  userName: string;
  taskCount: number;
  totalManHour: number;
  completedCount: number;
  inProgressCount: number;
  notStartedCount: number;
  otherCount: number;
}

export function getTaskWorkload(params: { startDate?: string; endDate?: string }) {
  return http.get<ApiResponse<{ items: TaskWorkloadDto[] }>>("/api/PROJ/task-workload", { params });
}

export function getTaskWorkloadDetail(params: { account: string; startDate?: string; endDate?: string }) {
  return http.get<ApiResponse<{ items: TaskDto[] }>>("/api/PROJ/task-workload-detail", { params });
}

export function sendTask(projId: number, taskId: number) {
  return http.request<ApiResponse<any>>("post", `/api/PROJ/${projId}/tasks/${taskId}/send`);
}
