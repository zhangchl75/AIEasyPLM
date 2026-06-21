import { http } from "@/utils/http";

export interface LoginDto {
  account: string;
  password: string;
}

export interface LoginResult {
  token: string;
  account: string;
  accountName?: string;
  userGroup?: string;
}

export interface ApiResponse<T> {
  code: number;
  message: string;
  data: T;
}

export function login(data: LoginDto) {
  return http.post<ApiResponse<LoginResult>>("/api/Auth/login", data);
}
