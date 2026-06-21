import { http } from "@/utils/http";

export interface PddfDto {
  id?: number;
  fileName?: string;
  fileNo?: string;
  fileClassCode?: string;
  dirCode?: string;
  owner?: string;
  creator?: string;
  checkoutStatus?: boolean;
  state?: string;
  remark?: string;
}

export interface PddvDto {
  id?: number;
  pddflId?: number;
  versionCode?: string;
  filePath?: string;
  createDate?: string;
  creator?: string;
  remark?: string;
}

// PDDFL 文档文件
export function getPddfList(p: { page?: number; pageSize?: number; keyword?: string }) {
  return http.get<any>("/api/PDDFL", { params: p });
}
export function getPddf(id: number) {
  return http.get<any>(`/api/PDDFL/${id}`);
}
export function createPddf(d: any) {
  return http.request<any>("post", "/api/PDDFL", { data: d });
}
export function updatePddf(id: number, d: any) {
  return http.request<any>("put", `/api/PDDFL/${id}`, { data: d });
}
export function deletePddf(id: number) {
  return http.request<any>("delete", `/api/PDDFL/${id}`);
}

// PDDVE 文档版本
export function getPddvList(p: { page?: number; pageSize?: number; pddflId?: number }) {
  return http.get<any>("/api/PDDVE", { params: p });
}
export function getPddv(id: number) {
  return http.get<any>(`/api/PDDVE/${id}`);
}
export function createPddv(d: any) {
  return http.request<any>("post", "/api/PDDVE", { data: d });
}
export function updatePddv(id: number, d: any) {
  return http.request<any>("put", `/api/PDDVE/${id}`, { data: d });
}
export function deletePddv(id: number) {
  return http.request<any>("delete", `/api/PDDVE/${id}`);
}
