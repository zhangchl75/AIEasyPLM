const Layout = () => import("@/layout/index.vue");
export default {
  path: "/basicdata", name: "BasicData", component: Layout, redirect: "/basicdata/dict",
  meta: { icon: "ep/collection", title: "基础数据", rank: 30 },
  children: [
    { path: "/basicdata/dict", name: "DataDict", component: () => import("@/views/basicdata/dict/index.vue"), meta: { title: "数据字典", showLink: true, keepAlive: true } },
    { path: "/basicdata/simplevalueset", name: "DataSimpleValueSet", component: () => import("@/views/basicdata/simplevalueset/index.vue"), meta: { title: "简单值集", showLink: true, keepAlive: true } },
    { path: "/basicdata/dept", name: "DataDept", component: () => import("@/views/basicdata/dept/index.vue"), meta: { title: "部门管理", showLink: true, keepAlive: true } },
    { path: "/basicdata/employee", name: "DataEmployee", component: () => import("@/views/basicdata/employee/index.vue"), meta: { title: "员工管理", showLink: true, keepAlive: true } },
    { path: "/basicdata/doctype", name: "DataDocType", component: () => import("@/views/basicdata/doctype/index.vue"), meta: { title: "文档类型", showLink: true, keepAlive: true } },
    { path: "/basicdata/doccategory", name: "DataDocCategory", component: () => import("@/views/basicdata/doccategory/index.vue"), meta: { title: "文档分类", showLink: true, keepAlive: true } },
    { path: "/basicdata/fileattr", name: "DataFileAttr", component: () => import("@/views/basicdata/fileattr/index.vue"), meta: { title: "文件属性", showLink: true, keepAlive: true } }
  ]
} satisfies RouteConfigsTable;
