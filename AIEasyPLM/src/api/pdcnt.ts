import { http } from "@/utils/http";
export function getPdcntList(p:{page?:number;pageSize?:number;keyword?:string}){return http.get<any>("/api/PDCNT",{params:p});}
export function getPdcnt(id:number){return http.get<any>(`/api/PDCNT/${id}`);}
export function createPdcnt(d:any){return http.request<any>("post","/api/PDCNT",{data:d});}
export function updatePdcnt(id:number,d:any){return http.request<any>("put",`/api/PDCNT/${id}`,{data:d});}
export function deletePdcnt(id:number){return http.request<any>("delete",`/api/PDCNT/${id}`);}
