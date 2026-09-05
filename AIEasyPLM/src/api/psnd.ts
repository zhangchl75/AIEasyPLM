import { http } from "@/utils/http";

export interface PsndDto {
  id: number; sendCode?: string; sendName?: string; sendDesc?: string;
  objectCode?: string; productionCode?: string; taskCode?: string;
  sender?: string; sendDate?: string; receiver?: string; receiveDepart?: string;
  receiveDate?: string; indate?: string; flowCode?: string; state?: string;
  dirCode?: string; sendLevel?: string; creator?: string; createDate?: string; remark?: string;
}

export interface PsndObjDto {
  id: number; psndId?: number; objectClass?: string; objectId?: string; objectVer?: string;
  objectDirId?: number; creator?: string; createDate?: string; remark?: string;
  objectCode?: string; objectName?: string; objectType?: string;
}

export interface ApiResponse<T> { code: number; message: string; data: T; }
export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }

// CRUD
export function getTableConfig() { return http.get<ApiResponse<any>>("/api/PSND/table-config"); }
export function getList(params: any) { return http.get<ApiResponse<PagedResult<PsndDto>>>("/api/PSND", { params }); }
export function getById(id: number) { return http.get<ApiResponse<PsndDto>>(`/api/PSND/${id}`); }
export function create(data: any) { return http.request<ApiResponse<PsndDto>>("post", "/api/PSND", { data }); }
export function update(id: number, data: any) { return http.request<ApiResponse<PsndDto>>("put", `/api/PSND/${id}`, { data }); }
export function remove(id: number) { return http.request<ApiResponse<boolean>>("delete", `/api/PSND/${id}`); }

// Objects
export function getObjects(psndId: number) { return http.get<ApiResponse<{ items: PsndObjDto[] }>>(`/api/PSND/${psndId}/objects`); }
export function addObject(psndId: number, data: any) { return http.request<ApiResponse<PsndObjDto>>("post", `/api/PSND/${psndId}/objects`, { data }); }
export function removeObject(psndId: number, objId: number) { return http.request<ApiResponse<boolean>>("delete", `/api/PSND/${psndId}/objects/${objId}`); }
export function collectObjects(psndId: number, data: any[]) { return http.request<ApiResponse<{ added: number }>>("post", `/api/PSND/${psndId}/collect-objects`, { data }); }

// Flow
export function getFlow(psndId: number) { return http.get<ApiResponse<any>>(`/api/PSND/${psndId}/flow`); }
export function getFlowTemplates() { return http.get<ApiResponse<{ items: any[] }>>("/api/PSND/flow-templates"); }
export function startFlow(psndId: number, flowTemplateId: number) { return http.request<ApiResponse<any>>("post", `/api/PSND/${psndId}/start-flow`, { data: { flowTemplateId } }); }
export function submitFlow(psndId: number) { return http.request<ApiResponse<any>>("post", `/api/PSND/${psndId}/submit-flow`); }
export function signNode(psndId: number, data: { nodeId: number; result?: string; desc?: string }) { return http.request<ApiResponse<any>>("post", `/api/PSND/${psndId}/sign-node`, { data }); }
export function revokeSign(psndId: number, data: { nodeId: number }) { return http.request<ApiResponse<any>>("post", `/api/PSND/${psndId}/revoke-sign`, { data }); }
export function deleteFlow(psndId: number) { return http.request<ApiResponse<any>>("delete", `/api/PSND/${psndId}/flow`); }
