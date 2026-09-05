<template>
  <div class="msg-page">
    <!-- 顶部工具栏 -->
    <el-card shadow="never" class="mb-4">
      <div class="flex items-center justify-between">
        <div class="flex items-center gap-3">
          <span class="text-lg font-medium">我的消息</span>
          <el-badge :value="unreadCount" :hidden="!unreadCount" :max="99" />
        </div>
        <div class="flex gap-2">
          <el-button type="primary" size="small" @click="showSendDialog = true">发送消息</el-button>
          <el-input v-model="keyword" placeholder="搜索消息标题..." clearable @keyup.enter="handleSearch" style="width:260px" />
        </div>
      </div>
    </el-card>

    <!-- 消息列表 -->
    <el-card shadow="never">
      <div v-loading="loading">
        <template v-if="messages.length">
          <div v-for="msg in messages" :key="msg.id" class="msg-item" :class="{ unread: !msg.isRead }" @click="toggleDetail(msg)">
            <div class="flex items-start gap-3">
              <!-- 左侧状态点 -->
              <div class="msg-dot" :class="msg.isRead ? 'read' : 'unread'"></div>
              <!-- 内容 -->
              <div class="flex-1 min-w-0">
                <div class="flex items-center gap-2 mb-1">
                  <span class="msg-title" :class="{ bold: !msg.isRead }">{{ msg.msgTitle || '(无标题)' }}</span>
                  <el-tag v-if="msg.msgLevel" size="small" :type="levelType(msg.msgLevel)">{{ msg.msgLevel }}</el-tag>
                  <el-tag v-if="msg.msgType" size="small" type="info" effect="plain">{{ msg.msgType }}</el-tag>
                </div>
                <div class="msg-content-preview" v-if="!msg._expanded">{{ msg.msg ? msg.msg.substring(0, 120) + (msg.msg.length > 120 ? '...' : '') : '(无内容)' }}</div>
              </div>
              <!-- 右侧信息 -->
              <div class="msg-meta text-right">
                <div class="text-sm text-gray-500">{{ msg.msgFrom || '-' }}</div>
                <div class="text-xs text-gray-400">{{ formatDate(msg.sendDate) }}</div>
                <el-button v-if="!msg.isRead" link type="primary" size="small" @click.stop="handleMarkRead(msg)">标为已读</el-button>
              </div>
            </div>
            <!-- 展开详情 -->
            <div v-if="msg._expanded" class="msg-detail mt-3 pt-3 border-t">
              <div class="text-sm whitespace-pre-wrap">{{ msg.msg || '(无内容)' }}</div>
              <div class="flex gap-4 mt-3 text-xs text-gray-400">
                <span>发送人：{{ msg.msgFrom || '-' }}</span>
                <span>发送时间：{{ formatDate(msg.sendDate) }}</span>
                <span v-if="msg.isRead">已读时间：{{ formatDate(msg.readDate) }}</span>
              </div>
            </div>
          </div>
        </template>
        <el-empty v-else description="暂无消息" />
      </div>

      <!-- 分页 -->
      <div v-if="total > 0" class="mt-4 flex justify-end">
        <el-pagination
          v-model:current-page="page" v-model:page-size="pageSize"
          :page-sizes="[10, 20, 50]" :total="total"
          layout="total, sizes, prev, pager, next, jumper"
          @size-change="fetchData" @current-change="fetchData"
        />
      </div>
    </el-card>

    <!-- 发送消息弹窗 -->
    <el-dialog v-model="showSendDialog" title="发送消息" width="700px" @close="resetSendForm">
      <div class="send-dialog">
        <!-- 左侧：接收人列表（多选） -->
        <div class="send-left">
          <div class="text-sm font-medium mb-2">选择接收人</div>
          <div class="send-user-list">
            <el-checkbox v-model="sendToAll" label="全部人员" class="all-check" />
            <el-divider />
            <el-checkbox-group v-model="selectedRecipients" :disabled="sendToAll">
              <div v-for="u in ausrList" :key="u.account" class="user-item">
                <el-checkbox :value="u.account" :label="u.account" :disabled="sendToAll">
                  {{ u.accountName || u.account }}
                </el-checkbox>
              </div>
            </el-checkbox-group>
          </div>
          <div class="text-xs text-gray-400 mt-1">已选 {{ sendToAll ? '全部人员' : selectedRecipients.length }} 人</div>
        </div>
        <!-- 右侧：消息表单 -->
        <div class="send-right">
          <el-form ref="sendFormRef" :model="sendForm" label-width="70px" size="small">
            <el-form-item label="消息类型">
              <el-select v-model="sendForm.msgType" style="width:100%" clearable filterable allow-create>
                <el-option v-for="t in msgTypes" :key="t" :label="t" :value="t" />
              </el-select>
            </el-form-item>
            <el-form-item label="消息级别">
              <el-select v-model="sendForm.msgLevel" style="width:100%" clearable>
                <el-option v-for="l in msgLevels" :key="l" :label="l" :value="l" />
              </el-select>
            </el-form-item>
            <el-form-item label="标题" :rules="[{ required: true, message: '请输入标题', trigger: 'blur' }]">
              <el-input v-model="sendForm.msgTitle" maxlength="50" show-word-limit />
            </el-form-item>
            <el-form-item label="内容">
              <el-input v-model="sendForm.msg" type="textarea" :rows="6" placeholder="请输入消息内容..." />
            </el-form-item>
          </el-form>
        </div>
      </div>
      <template #footer>
        <el-button @click="showSendDialog = false">取消</el-button>
        <el-button type="primary" :loading="sending" @click="handleSend">发送</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "MyMessages" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getList, markAsRead, create, type AmsgDto } from "@/api/amsg";

const loading = ref(false);
const messages = ref<(AmsgDto & { _expanded?: boolean })[]>([]);
const keyword = ref("");
const page = ref(1);
const pageSize = ref(10);
const total = ref(0);

const unreadCount = computed(() => messages.value.filter(m => !m.isRead).length);

// 发送消息
const showSendDialog = ref(false);
const sending = ref(false);
const sendFormRef = ref<FormInstance>();
const sendForm = reactive({ msgType: "", msgLevel: "", msgTitle: "", msg: "" });
const msgTypes = ["通知", "消息", "待办"];
const msgLevels = ["普通", "重要", "紧急"];
const ausrList = ref<any[]>([]);
const sendToAll = ref(false);
const selectedRecipients = ref<string[]>([]);

async function loadAusr() {
  const r = await http.get<any>("/api/AUSR?pageSize=9999");
  if (r.code === 200) ausrList.value = r.data.items || [];
}

function resetSendForm() {
  sendFormRef.value?.resetFields();
  Object.assign(sendForm, { msgType: "", msgLevel: "", msgTitle: "", msg: "" });
  sendToAll.value = false;
  selectedRecipients.value = [];
}

async function handleSend() {
  if (!sendToAll.value && selectedRecipients.value.length === 0) {
    ElMessage.warning("请选择接收人"); return;
  }
  sending.value = true;
  try {
    const recipients = sendToAll.value ? [""] : selectedRecipients.value;
    let ok = 0, fail = 0;
    for (const rcpt of recipients) {
      try {
        const res = await create({ ...sendForm, msgToRange: rcpt });
        if (res.code === 200) ok++; else fail++;
      } catch { fail++; }
    }
    if (ok > 0) { ElMessage.success(`已发送 ${ok} 条消息`); showSendDialog.value = false; fetchData(); }
    else ElMessage.error("发送失败，请检查网络或权限");
  } catch (e: any) { ElMessage.error(e?.message || "发送失败"); }
  finally { sending.value = false; }
}

function levelType(level: string) {
  const m: Record<string, string> = { 紧急: "danger", 重要: "warning", 高: "warning", 中: "primary", 低: "info" };
  for (const [k, v] of Object.entries(m)) if (level.includes(k)) return v;
  return "info";
}

function formatDate(d: any) {
  if (!d) return "-";
  const s = typeof d === "string" ? d : d.toString();
  return s.split("T")[0] + " " + (s.split("T")[1]?.substring(0, 8) || "");
}

async function fetchData() {
  loading.value = true;
  try {
    const res = await getList({ page: page.value, pageSize: pageSize.value, keyword: keyword.value || undefined });
    if (res.code === 200) {
      messages.value = (res.data.items || []).map((m: any) => ({ ...m, _expanded: false }));
      total.value = res.data.total;
    }
  } finally { loading.value = false; }
}

function handleSearch() {
  page.value = 1;
  fetchData();
}

function toggleDetail(msg: any) {
  msg._expanded = !msg._expanded;
}

async function handleMarkRead(msg: AmsgDto) {
  const res = await markAsRead(msg.id);
  if (res.code === 200) {
    msg.isRead = true;
    ElMessage.success("已标记为已读");
  } else {
    ElMessage.error(res.message);
  }
}

onMounted(() => { loadAusr(); fetchData(); });
</script>

<style scoped>
.msg-page { padding: 16px; }
.mb-4 { margin-bottom: 16px; }
.mb-1 { margin-bottom: 4px; }
.mt-3 { margin-top: 12px; }
.mt-4 { margin-top: 16px; }
.pt-3 { padding-top: 12px; }
.gap-2 { gap: 8px; }
.gap-3 { gap: 12px; }
.gap-4 { gap: 16px; }
.min-w-0 { min-width: 0; }
.flex-1 { flex: 1; }
.text-lg { font-size: 18px; }
.text-sm { font-size: 14px; }
.text-xs { font-size: 12px; }
.text-right { text-align: right; }
.text-gray-400 { color: #b0b0b0; }
.text-gray-500 { color: #909399; }
.font-medium { font-weight: 500; }
.flex { display: flex; }
.items-center { align-items: center; }
.items-start { align-items: flex-start; }
.justify-between { justify-content: space-between; }
.justify-end { justify-content: flex-end; }
.border-t { border-top: 1px solid #ebeef5; }
.whitespace-pre-wrap { white-space: pre-wrap; }

.msg-item {
  padding: 16px 12px;
  border-radius: 8px;
  cursor: pointer;
  transition: background 0.15s;
  border-bottom: 1px solid #f0f0f0;
}
.msg-item:last-child { border-bottom: none; }
.msg-item:hover { background: #f8f9fb; }
.msg-item.unread { background: #f0f5ff; }
.msg-item.unread:hover { background: #e6f0ff; }

.msg-dot {
  width: 10px; height: 10px; min-width: 10px;
  border-radius: 50%; margin-top: 6px;
}
.msg-dot.unread { background: #409eff; }
.msg-dot.read { background: #d0d0d0; }

.msg-title { font-size: 15px; }
.msg-title.bold { font-weight: 600; }

.msg-content-preview {
  font-size: 13px; color: #909399;
  overflow: hidden; text-overflow: ellipsis; white-space: nowrap;
}

.msg-meta { min-width: 120px; }

.msg-detail {
  margin-left: 22px;
  color: #606266;
}

/* 发送消息弹窗 */
.send-dialog { display: flex; gap: 16px; height: 400px; }
.send-left {
  width: 220px; flex-shrink: 0;
  border: 1px solid #e4e7ed; border-radius: 6px; padding: 10px;
  display: flex; flex-direction: column;
}
.send-user-list { flex: 1; overflow-y: auto; }
.send-user-list .all-check { margin-bottom: 4px; }
.send-user-list .user-item { padding: 2px 0; }
.send-right { flex: 1; overflow-y: auto; }
</style>
