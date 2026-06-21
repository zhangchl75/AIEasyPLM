import { http } from "@/utils/http";
export function getDdtpList(p:{page?:number;pageSize?:number;keyword?:string}){return http.get<any>("/api/DDTP",{params:p});}
export function getDdtp(id:string){return http.get<any>(`/api/DDTP/${id}`);}
export function createDdtp(d:any){return http.request<any>("post","/api/DDTP",{data:d});}
export function updateDdtp(id:string,d:any){return http.request<any>("put",`/api/DDTP/${id}`,{data:d});}
export function deleteDdtp(id:string){return http.request<any>("delete",`/api/DDTP/${id}`);}
