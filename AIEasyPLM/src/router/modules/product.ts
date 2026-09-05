const Layout = () => import("@/layout/index.vue");
export default {
  path: "/product", name: "Product", component: Layout, redirect: "/product/home",
  meta: { icon: "ep/goods", title: "产品管理", rank: 10 },
  children: [
    { path: "/product/library", name: "ProductLibrary", component: () => import("@/views/product/library/index.vue"), meta: { title: "产品库", showLink: true, keepAlive: true } },
    { path: "/product/library-detail", name: "ProductLibraryDetail", component: () => import("@/views/product/library/detail.vue"), meta: { title: "产品库详情", showLink: true, hidden: true, showParent: true, keepAlive: true } },
    { path: "/product/object-detail", name: "ProductObjectDetail", component: () => import("@/views/product/object-detail/index.vue"), meta: { title: "对象详细", showLink: false, hidden: true, showParent: true, keepAlive: true } },
    { path: "/product/selfmade", name: "ProductSelfMade", component: () => import("@/views/product/selfmade/index.vue"), meta: { title: "自制件库", showLink: true, keepAlive: true } },
    { path: "/product/standard", name: "ProductStandard", component: () => import("@/views/product/standard/index.vue"), meta: { title: "标准件库", showLink: true, keepAlive: true } },
    { path: "/product/general", name: "ProductGeneral", component: () => import("@/views/product/general/index.vue"), meta: { title: "通用件库", showLink: true, keepAlive: true } },
    { path: "/product/enterprise", name: "ProductEnterprise", component: () => import("@/views/product/enterprise/index.vue"), meta: { title: "企标件库", showLink: true, keepAlive: true } },
    { path: "/product/storage", name: "ProductStorage", component: () => import("@/views/product/storage/index.vue"), meta: { title: "存储库", showLink: true, keepAlive: true } },
    { path: "/product/release", name: "ProductRelease", component: () => import("@/views/product/release/index.vue"), meta: { title: "发放单", showLink: true, keepAlive: true } },
    { path: "/product/release-detail", name: "ProductReleaseDetail", component: () => import("@/views/product/release/detail.vue"), meta: { title: "发放单详情", showLink: false, hidden: true, showParent: true, keepAlive: false } }
  ]
} satisfies RouteConfigsTable;
