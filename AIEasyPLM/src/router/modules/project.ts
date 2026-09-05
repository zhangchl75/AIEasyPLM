const Layout = () => import("@/layout/index.vue");
export default {
  path: "/project", name: "Project", component: Layout, redirect: "/project/list",
  meta: { icon: "ep/notebook", title: "项目管理", rank: 20 },
  children: [
    { path: "/project/list", name: "ProjectList", component: () => import("@/views/project/list/index.vue"), meta: { title: "项目列表", showLink: true, keepAlive: true } },
    { path: "/project/detail", name: "ProjectDetail", component: () => import("@/views/project/detail/index.vue"), meta: { title: "项目详情", showLink: false, hidden: true, showParent: true, keepAlive: false } },
    { path: "/project/taskstats", name: "ProjectTaskStats", component: () => import("@/views/project/taskstats/index.vue"), meta: { title: "任务统计", showLink: true, keepAlive: true } }
  ]
} satisfies RouteConfigsTable;
