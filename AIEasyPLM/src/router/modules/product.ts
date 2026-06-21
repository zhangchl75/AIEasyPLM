const Layout = () => import("@/layout/index.vue");
export default {
  path: "/product", name: "Product", component: Layout, redirect: "/product/home",
  meta: { icon: "ep/goods", title: "产品管理", rank: 10 },
  children: [
    { path: "/product/library", name: "ProductLibrary", component: () => import("@/views/product/library/index.vue"), meta: { title: "产品库", showLink: true, keepAlive: true } },
    { path: "/product/library-detail", name: "ProductLibraryDetail", component: () => import("@/views/product/library/detail.vue"), meta: { title: "产品库详情", showLink: true, hidden: true, showParent: true, keepAlive: true } },
    { path: "/product/object-detail", name: "ProductObjectDetail", component: () => import("@/views/product/object-detail/index.vue"), meta: { title: "对象详细", showLink: false, hidden: true, showParent: true, keepAlive: true } },
    { path: "/product/parts", name: "ProductParts", component: () => import("@/views/product/parts/index.vue"), meta: { title: "零部件库", showLink: true, keepAlive: true } },
    { path: "/product/storage", name: "ProductStorage", component: () => import("@/views/product/storage/index.vue"), meta: { title: "存储库", showLink: true, keepAlive: true } },
    { path: "/product/flow", name: "ProductFlow", component: () => import("@/views/product/flow/index.vue"), meta: { title: "流程单", showLink: true, keepAlive: true } },
    { path: "/product/release", name: "ProductRelease", component: () => import("@/views/product/release/index.vue"), meta: { title: "发放单", showLink: true, keepAlive: true } }
  ]
} satisfies RouteConfigsTable;
