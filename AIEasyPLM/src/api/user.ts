import { http } from "@/utils/http";

export type UserResult = {
  success: boolean;
  data: {
    /** 头像 */
    avatar: string;
    /** 用户名 */
    username: string;
    /** 昵称 */
    nickname: string;
    /** 当前登录用户的角色 */
    roles: Array<string>;
    /** 按钮级别权限 */
    permissions: Array<string>;
    /** `token` */
    accessToken: string;
    /** 用于调用刷新`accessToken`的接口时所需的`token` */
    refreshToken: string;
    /** `accessToken`的过期时间（格式'xxxx/xx/xx xx:xx:xx'） */
    expires: Date;
  };
};

export type RefreshTokenResult = {
  success: boolean;
  data: {
    /** `token` */
    accessToken: string;
    /** 用于调用刷新`accessToken`的接口时所需的`token` */
    refreshToken: string;
    /** `accessToken`的过期时间（格式'xxxx/xx/xx xx:xx:xx'） */
    expires: Date;
  };
};

/** 登录 — 适配后端的 /api/Auth/login 接口 */
export const getLogin = async (data?: object) => {
  // Map frontend field names to backend field names
  const payload = {
    account: (data as any)?.username || "",
    password: (data as any)?.password || ""
  };
  // res = ApiResponse<LoginResultDto> (http interceptor already extracted response.data)
  const res: any = await http.request<any>("post", "/api/Auth/login", { data: payload });
  const backendData = res?.data;
  const expires = new Date(Date.now() + 2 * 60 * 60 * 1000);
  return {
    success: res?.code === 200,
    data: {
      accessToken: backendData?.token || "",
      refreshToken: backendData?.token || "",
      expires: expires,
      username: backendData?.account || "",
      nickname: backendData?.accountName || "",
      avatar: "",
      roles: backendData?.userGroup ? [backendData.userGroup] : [],
      permissions: ["*:*:*"]
    }
  } as UserResult;
};

/** 刷新`token` */
export const refreshTokenApi = (data?: object) => {
  return http.request<RefreshTokenResult>("post", "/refresh-token", { data });
};
