import { http } from "@/utils/http";

export interface AuthDto {
  authCode: string;
  authName: string;
  menuName?: string;
  authType?: string;
  state?: boolean;
  remark?: string;
}

export interface AuthvalDto {
  id: number;
  authCode: string;
  account: string;
  isUser?: boolean;
  startTime?: string;
  endTime?: string;
  authObj?: string;
  authObjClass?: string;
}

export interface ApiResponse<T> {
  code: number;
  message: string;
  data: T;
}

export interface AuthGrantItem {
  code: string;
  obj?: string;
  objClass?: string;
  start?: string;
  end?: string;
}

export interface AuthBatchDto {
  account: string;
  isUser?: boolean;
  add: AuthGrantItem[];
  remove: AuthGrantItem[];
}

// 获取全部权限定义
export function getAllAuth() {
  return http.get<ApiResponse<AuthDto[]>>("/api/AUTHPerm");
}

// 查询用户/角色的已有权限
export function getValues(account: string, isUser: boolean) {
  return http.get<ApiResponse<AuthvalDto[]>>("/api/AUTHPerm/values", { params: { account, isUser } });
}

// 批量保存
export function batchSave(data: AuthBatchDto) {
  return http.request<ApiResponse<boolean>>("post", "/api/AUTHPerm/batch", { data });
}
