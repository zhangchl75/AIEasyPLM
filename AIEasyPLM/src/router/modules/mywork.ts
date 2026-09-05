const Layout = () => import("@/layout/index.vue");
export default {
  path: "/mywork",
  name: "MyWork",
  component: Layout,
  redirect: "/mywork/tasklist",
  meta: { icon: "ep/timer", title: "我的工作", rank: 9 },
  children: [
    {
      path: "/mywork/tasklist",
      name: "TaskList",
      component: () => import("@/views/mywork/tasklist/index.vue"),
      meta: { title: "任务列表", showLink: true, keepAlive: true, showParent: true }
    },
    {
      path: "/mywork/taskdetail",
      name: "TaskDetail",
      component: () => import("@/views/mywork/taskdetail/index.vue"),
      meta: { title: "任务详情", showLink: false }
    },
    {
      path: "/mywork/workspace",
      name: "MyWorkSpace",
      component: () => import("@/views/product/workspace/index.vue"),
      meta: { title: "工作区", showLink: true, keepAlive: true }
    },
    {
      path: "/mywork/workspace-detail",
      name: "WorkSpaceDetail",
      component: () => import("@/views/mywork/workspace-detail/index.vue"),
      meta: { title: "工作区详情", showLink: true, hidden: true, showParent: true, keepAlive: true }
    },
    {
      path: "/mywork/messages",
      name: "MyMessages",
      component: () => import("@/views/mywork/messages/index.vue"),
      meta: { title: "我的消息", showLink: true, keepAlive: true }
    }
  ]
};
