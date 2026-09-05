const Layout = () => import("@/layout/index.vue");
export default {
  path: "/system", name: "System", component: Layout, redirect: "/system/user",
  meta: { icon: "ep/setting", title: "系统管理", rank: 99 },
  children: [
    { path: "/system/user", name: "UserManagement", component: () => import("@/views/system/user/index.vue"), meta: { title: "用户管理", showLink: true, keepAlive: true } },
    { path: "/system/formsetting", name: "FormSetting", component: () => import("@/views/system/formsetting/index.vue"), meta: { title: "表单设置", showLink: true, keepAlive: true } },
    { path: "/system/role", name: "RoleManagement", component: () => import("@/views/system/role/index.vue"), meta: { title: "角色管理", showLink: true, keepAlive: true } },
    { path: "/system/permission", name: "PermissionSetting", component: () => import("@/views/system/permission/index.vue"), meta: { title: "权限设置", showLink: true, keepAlive: true } },
    { path: "/system/flowtemplate", name: "FlowTemplate", component: () => import("@/views/system/flowtemplate/index.vue"), meta: { title: "流程模板", showLink: true, keepAlive: true } },
    { path: "/system/flowtemplate/design", name: "FlowTemplateDesign", component: () => import("@/views/system/flowtemplate/design/index.vue"), meta: { title: "流程设计", showLink: false, hidden: true, showParent: true, keepAlive: false } },
    { path: "/system/sysparam", name: "SysParam", component: () => import("@/views/system/sysparam/index.vue"), meta: { title: "系统参数", showLink: true, keepAlive: true } },
    { path: "/system/auditlog", name: "AuditLog", component: () => import("@/views/system/auditlog/index.vue"), meta: { title: "操作日志", showLink: true, keepAlive: true } },
    { path: "/system/changepwd", name: "ChangePwd", component: () => import("@/views/system/changepwd/index.vue"), meta: { title: "修改密码", showLink: true, keepAlive: true } }
  ]
} satisfies RouteConfigsTable;
