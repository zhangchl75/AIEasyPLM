import { http } from "@/utils/http";

export interface AclnDto {
  id: string;
  tablename?: string;
  columnname?: string;
  chname?: string;
  enname?: string;
  displayindex?: number;
  isvisable: boolean;
  isfix: boolean;
  isreadonly: boolean;
  colwidth: number;
  ruleNo?: number;
  ruleDisplay: boolean;
  isNeed?: boolean;
  isNotNull?: boolean;
  isKey?: boolean;
  defaultValue?: string;
  defaultSort?: string;
  remark?: string;
}

export function getAclnList(p: { page?: number; pageSize?: number; tableName?: string; keyword?: string }) {
  return http.get<any>("/api/ACLN", { params: p });
}
export function getAclnTables() { return http.get<any>("/api/ACLN/tables"); }
export function getAcln(id: string) { return http.get<any>(`/api/ACLN/${id}`); }
export function createAcln(data: AclnDto) { return http.request<any>("post", "/api/ACLN", { data }); }
export function updateAcln(id: string, data: AclnDto) { return http.request<any>("put", `/api/ACLN/${id}`, { data }); }
export function deleteAcln(id: string) { return http.request<any>("delete", `/api/ACLN/${id}`); }
