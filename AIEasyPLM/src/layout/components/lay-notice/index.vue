<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from "vue";
import { TabItem } from "./data";
import NoticeList from "./components/NoticeList.vue";
import BellIcon from "~icons/ep/bell";
import { http } from "@/utils/http";

const noticesNum = ref(0);
const activeKey = ref("1");
const notices = ref<TabItem[]>([
  { key: "1", name: "通知", list: [], emptyText: "暂无通知" },
  { key: "2", name: "消息", list: [], emptyText: "暂无消息" },
  { key: "3", name: "待办", list: [], emptyText: "暂无待办" },
]);

const msgTypeMap: Record<string, string> = { "通知": "1", "消息": "2", "待办": "3" };

async function loadMessages() {
  try {
    const r = await http.get<any>("/api/AMSG", { params: { page: 1, pageSize: 50 } });
    if (r.code === 200) {
      const msgs = r.data.items || [];
      notices.value.forEach(t => t.list = []);
      let total = 0;
      for (const m of msgs) {
        const key = msgTypeMap[m.msgType] || "2";
        const tab = notices.value.find(t => t.key === key);
        if (tab) {
          tab.list.push({
            avatar: "",
            title: m.msgTitle || "(无标题)",
            datetime: formatNoticeDate(m.sendDate),
            type: key,
            description: m.msg || "",
            extra: m.msgLevel || "",
            status: m.msgLevel === "紧急" ? "danger" : m.msgLevel === "重要" ? "warning" : "info",
          });
          total++;
        }
      }
      noticesNum.value = total;
    }
  } catch { /* ignore */ }
}

// 静默刷新：只拿总数更新铃铛红点
async function refreshBadge() {
  try {
    const r = await http.get<any>("/api/AMSG", { params: { page: 1, pageSize: 1 } });
    if (r.code === 200) noticesNum.value = r.data.total ?? 0;
  } catch { /* ignore */ }
}

function formatNoticeDate(d: string) {
  if (!d) return "";
  const date = new Date(d);
  const now = new Date();
  const diff = now.getTime() - date.getTime();
  if (diff < 3600000) return Math.floor(diff / 60000) + "分钟前";
  if (diff < 86400000) return Math.floor(diff / 3600000) + "小时前";
  return d.split("T")[0];
}

let timer: ReturnType<typeof setInterval> | null = null;

onMounted(() => {
  loadMessages();
  timer = setInterval(refreshBadge, 30000); // 每30秒静默更新红点数
});

onUnmounted(() => {
  if (timer) clearInterval(timer);
});

// 打开下拉时刷新
function onDropdownVisible(visible: boolean) {
  if (visible) loadMessages();
}

const getLabel = computed(
  () => (item: TabItem) =>
    item.name + (item.list.length > 0 ? "(" + item.list.length + ")" : "")
);
</script>

<template>
  <el-dropdown trigger="click" placement="bottom-end" @visible-change="onDropdownVisible">
    <span
      :class="[
        'dropdown-badge',
        'navbar-bg-hover',
        'select-none',
        Number(noticesNum) !== 0 && 'mr-[10px]'
      ]"
    >
      <el-badge :value="Number(noticesNum) === 0 ? '' : noticesNum" :max="99">
        <span class="header-notice-icon">
          <IconifyIconOffline :icon="BellIcon" />
        </span>
      </el-badge>
    </span>
    <template #dropdown>
      <el-dropdown-menu>
        <el-tabs
          v-model="activeKey"
          :stretch="true"
          class="dropdown-tabs"
          :style="{ width: notices.length === 0 ? '200px' : '330px' }"
        >
          <el-empty
            v-if="notices.length === 0"
            description="暂无消息"
            :image-size="60"
          />
          <span v-else>
            <template v-for="item in notices" :key="item.key">
              <el-tab-pane :label="getLabel(item)" :name="`${item.key}`">
                <el-scrollbar max-height="330px">
                  <div class="noticeList-container">
                    <NoticeList :list="item.list" :emptyText="item.emptyText" />
                  </div>
                </el-scrollbar>
              </el-tab-pane>
            </template>
          </span>
        </el-tabs>
      </el-dropdown-menu>
    </template>
  </el-dropdown>
</template>

<style lang="scss" scoped>
.dropdown-badge {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 40px;
  height: 48px;
  cursor: pointer;

  .header-notice-icon {
    font-size: 18px;
  }
}

.dropdown-tabs {
  .noticeList-container {
    padding: 15px 24px 0;
  }

  :deep(.el-tabs__header) {
    margin: 0;
  }

  :deep(.el-tabs__nav-wrap)::after {
    height: 1px;
  }

  :deep(.el-tabs__nav-wrap) {
    padding: 0 36px;
  }
}
</style>
