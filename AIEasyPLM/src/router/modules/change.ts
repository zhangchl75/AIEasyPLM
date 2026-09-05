const Layout = () => import("@/layout/index.vue");
const ChngList = () => import("@/views/change/engineering/index.vue");
const ChngDetail = () => import("@/views/change/engineering/detail.vue");

export default {
  path: "/change", name: "Change", component: Layout, redirect: "/change/engineering",
  meta: { icon: "ep/edit", title: "变更管理", rank: 25 },
  children: [
    { path: "/change/engineering", name: "ChangeEngineering", component: ChngList, meta: { title: "工程变更", changeType: "PDM_CHANGE_TYPE3", showLink: true, keepAlive: true } },
    { path: "/change/engineering-detail", name: "ChangeEngineeringDetail", component: ChngDetail, meta: { title: "变更单详情", showLink: false, hidden: true, showParent: true, keepAlive: true } },
    { path: "/change/status-upgrade", name: "ChangeStatusUpgrade", component: ChngList, meta: { title: "状态升级", changeType: "PDM_CHANGE_TYPE1", showLink: true, keepAlive: true } },
    { path: "/change/version-revision", name: "ChangeVersionRevision", component: ChngList, meta: { title: "版本修订", changeType: "PDM_CHANGE_TYPE2", showLink: true, keepAlive: true } },
    { path: "/change/issue-report", name: "ChangeIssueReport", component: ChngList, meta: { title: "问题报告", changeType: "PDM_CHANGE_TYPE4", showLink: true, keepAlive: true } }
  ]
} satisfies RouteConfigsTable;
