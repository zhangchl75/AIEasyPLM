<template>
  <el-card shadow="never">
    <!-- 无流程 -->
    <div v-if="!flowData.flow" class="text-center py-4">
      <p class="text-gray-400 mb-4">暂无审批流程</p>
      <el-button type="primary" @click="showTemplateDialog=true" :disabled="!editable">选择流程模板</el-button>
    </div>
    <template v-else>
      <!-- 操作按钮 -->
      <div class="flex justify-end mb-2 gap-2">
        <el-button type="primary" size="small" @click="handleSubmitFlow" :disabled="!canSubmitFlow">提交流程</el-button>
        <el-button type="danger" size="small" @click="handleDeleteFlow" :disabled="!canDeleteFlow">删除流程</el-button>
      </div>
      <!-- 流程信息 -->
      <el-descriptions :column="3" border size="small" class="mb-3">
        <el-descriptions-item label="流程名称">{{ flowData.flow.flowName || '-' }}</el-descriptions-item>
        <el-descriptions-item label="流程编码">{{ flowData.flow.flowCode || '-' }}</el-descriptions-item>
        <el-descriptions-item label="状态">{{ flowStateMap[flowData.flow.flowState] || flowData.flow.flowState || '-' }}</el-descriptions-item>
      </el-descriptions>
      <!-- 节点列表 -->
      <div class="text-base font-medium mb-2">审批节点</div>
      <el-table :data="flowData.nodes" border stripe size="small">
        <el-table-column prop="fNodeNo" label="序号" width="50" />
        <el-table-column prop="fNodeName" label="节点名称" width="110" />
        <el-table-column label="签署人" width="100">
          <template #default="{row:r}">{{ userMap[r.checker]||r.checker||'-' }}</template>
        </el-table-column>
        <el-table-column label="实际签署人" width="100">
          <template #default="{row:r}">{{ userMap[r.realyChecker]||r.realyChecker||'-' }}</template>
        </el-table-column>
        <el-table-column prop="checkerResult" label="结果" width="70" />
        <el-table-column prop="checkerDesc" label="意见" min-width="120" show-overflow-tooltip />
        <el-table-column label="节点状态" width="90">
          <template #default="{row:r}">
            <el-tag size="small" :type="r.fNodeState==='PDM_FLOWNODESTATE2'?'success':'info'">
              {{ r.fNodeState==='PDM_FLOWNODESTATE2'?'已签署':'待签署' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="checkDate" label="签署时间" width="100">
          <template #default="{row:r}">{{ r.checkDate?.split('T')[0]||'-' }}</template>
        </el-table-column>
        <el-table-column label="操作" width="230" fixed="right">
          <template #default="{row:r}">
            <el-button link type="info" size="small" @click="showNodeProps(r)">属性</el-button>
            <el-button v-if="r.fNodeState==='PDM_FLOWNODESTATE2' && r.fNodeNo!==1 && r.realyChecker===currentAccount && canRevokeNode(r)" link type="warning" size="small" @click="handleRevokeSign(r)">撤销</el-button>
            <template v-else-if="r.fNodeState==='PDM_FLOWNODESTATE1' && isCurrentPendingNode(r) && isChecker(r)">
              <el-button v-if="r.fNodeNo!==1" link type="primary" size="small" @click="showSignDialog(r,'sign')">签署</el-button>
              <el-button v-if="r.fNodeNo!==1" link type="danger" size="small" @click="showSignDialog(r,'return')">退回</el-button>
            </template>
            <el-button v-if="r.fNodeState==='PDM_FLOWNODESTATE1' && r.isCanSelect && canSubmitFlow && r.fNodeNo!==1" link type="primary" size="small" @click="showCheckerDialog(r)">选择签署人</el-button>
          </template>
        </el-table-column>
      </el-table>
    </template>

    <!-- 选择流程模板 -->
    <el-dialog v-model="showTemplateDialog" title="选择流程模板" width="600px">
      <el-table :data="flowTemplates" border stripe size="small" highlight-current-row @row-click="selectedTemplate=$event" max-height="400">
        <el-table-column type="index" label="#" width="40" />
        <el-table-column prop="flowName" label="模板名称" min-width="140" />
        <el-table-column prop="flowCode" label="编码" width="120" />
        <el-table-column prop="flowDesc" label="描述" min-width="120" show-overflow-tooltip />
      </el-table>
      <template #footer>
        <el-button @click="showTemplateDialog=false">取消</el-button>
        <el-button type="primary" :disabled="!selectedTemplate" @click="handleStartFlow">确定</el-button>
      </template>
    </el-dialog>

    <!-- 签署/退回意见弹窗 -->
    <el-dialog v-model="signDialogVisible" :title="signMode==='sign'?'签署意见':'退回意见'" width="400px">
      <el-input v-model="signComment" type="textarea" :rows="3" :placeholder="signMode==='sign'?'请输入签署意见':'请输入退回原因'" />
      <template #footer>
        <el-button @click="signDialogVisible=false">取消</el-button>
        <el-button type="primary" @click="handleSignSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- 选择签署人弹窗 -->
    <el-dialog v-model="checkerDialogVisible" title="选择签署人" width="400px">
      <el-table :data="signingUsers" border stripe size="small" highlight-current-row @row-click="selectedChecker=$event" max-height="300">
        <el-table-column prop="account" label="账号" width="120" />
        <el-table-column prop="accountName" label="姓名" min-width="120" />
      </el-table>
      <template #footer>
        <el-button @click="checkerDialogVisible=false">取消</el-button>
        <el-button type="primary" :disabled="!selectedChecker" @click="handleChooseCheckerSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- 节点属性弹窗 -->
    <el-dialog v-model="nodePropsVisible" title="节点属性" width="500px">
      <el-descriptions :column="1" border size="small">
        <el-descriptions-item v-for="f in nodePropsFields" :key="f.name" :label="f.label">{{ formatNodeProp(f.name, nodePropsData[f.name]) }}</el-descriptions-item>
      </el-descriptions>
      <template #footer>
        <el-button @click="nodePropsVisible=false">关闭</el-button>
      </template>
    </el-dialog>
  </el-card>
</template>

<script setup lang="ts">
import { ref, reactive, computed, watch, onMounted } from "vue";
import { ElMessage, ElMessageBox } from "element-plus";
import { http } from "@/utils/http";

const props = defineProps<{
  apiPrefix: string;       // e.g. "/api/CHNG" or "/api/PROJ"
  objectId: number;
  editable: boolean;
  userMap: Record<string, string>;
  currentAccount: string;
}>();

const emit = defineEmits<{ refreshed: [] }>();

const flowData = reactive<{ flow: any; nodes: any[] }>({ flow: null, nodes: [] });
const flowStateMap: Record<string,string> = { 'PDM_FLOWSTATE1':'审批中', 'PDM_FLOWSTATE2':'已完成', 'PDM_FLOWSTATE3':'已退回' };

const canSubmitFlow = computed(() => {
  if (!flowData.flow || !flowData.nodes.length) return false;
  const firstNode = flowData.nodes.find((n: any) => n.fNodeNo === 1);
  return firstNode?.fNodeState === "PDM_FLOWNODESTATE1";
});
const canDeleteFlow = computed(() => {
  if (!flowData.flow || !flowData.nodes.length) return false;
  return !flowData.nodes.some((n: any) => n.fNodeNo !== 1 && n.fNodeState !== "PDM_FLOWNODESTATE1");
});

function isChecker(node: any) {
  return node.checker === props.currentAccount || node.realyChecker === props.currentAccount;
}
const isCurrentPendingNode = (node: any) => {
  for (const n of flowData.nodes) {
    if (n.fNodeState === 'PDM_FLOWNODESTATE2') continue;
    return n.id === node.id;
  }
  return false;
};
const canRevokeNode = (node: any) => {
  const nextNode = flowData.nodes.find((n: any) => n.fNodeNo === node.fNodeNo + 1);
  return !nextNode || nextNode.fNodeState !== 'PDM_FLOWNODESTATE2';
};

// 加载流程
async function loadFlow() {
  if (!props.objectId) return;
  try {
    const r = await http.get<any>(`${props.apiPrefix}/${props.objectId}/flow`);
    if (r.code === 200 && r.data?.flow) { flowData.flow = r.data.flow; flowData.nodes = r.data.nodes || []; }
    else { flowData.flow = null; flowData.nodes = []; }
  } catch { flowData.flow = null; flowData.nodes = []; }
}

// 选择模板
const showTemplateDialog = ref(false);
const flowTemplates = ref<any[]>([]);
const selectedTemplate = ref<any>(null);

watch(showTemplateDialog, async (v) => { if (v) { selectedTemplate.value = null; await loadFlowTemplates(); } });

async function loadFlowTemplates() {
  try {
    const r = await http.get<any>(`${props.apiPrefix}/flow-templates`);
    if (r.code === 200) flowTemplates.value = r.data.items || [];
  } catch { flowTemplates.value = []; }
}

async function handleStartFlow() {
  if (!selectedTemplate.value) return;
  try {
    const res = await http.request<any>("post", `${props.apiPrefix}/${props.objectId}/start-flow`, { data: { flowTemplateId: selectedTemplate.value.id } });
    if (res.code === 200) { ElMessage.success("流程创建成功"); showTemplateDialog.value = false; await loadFlow(); emit('refreshed'); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

async function handleSubmitFlow() {
  await ElMessageBox.confirm("确认提交审批流程？", "提交确认", { type: "info" });
  try {
    const res = await http.request<any>("post", `${props.apiPrefix}/${props.objectId}/submit-flow`);
    if (res.code === 200) { ElMessage.success("流程已提交"); await loadFlow(); emit('refreshed'); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

// 签署/退回
const signDialogVisible = ref(false);
const signMode = ref("sign");
const signComment = ref("");
const signTargetNode = ref<any>(null);

function showSignDialog(node: any, mode: string) {
  signTargetNode.value = node; signMode.value = mode; signComment.value = ""; signDialogVisible.value = true;
}

async function handleSignSubmit() {
  const node = signTargetNode.value; if (!node) return;
  try {
    let res: any;
    if (signMode.value === "sign") {
      res = await http.request<any>("post", `${props.apiPrefix}/${props.objectId}/sign-node`, { data: { nodeId: node.id, result: "同意", desc: signComment.value } });
    } else {
      res = await http.request<any>("post", `${props.apiPrefix}/${props.objectId}/return-node`, { data: { nodeId: node.id, desc: signComment.value } });
    }
    if (res.code === 200) { ElMessage.success(signMode.value === "sign" ? (res.data.allDone ? "全部签署完成！" : "签署成功") : "已退回"); signDialogVisible.value = false; await loadFlow(); emit('refreshed'); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

async function handleRevokeSign(node: any) {
  await ElMessageBox.confirm(`确认撤销节点 "${node.fNodeName}" 的签署？`, "撤销确认", { type: "warning" });
  try {
    const res = await http.request<any>("post", `${props.apiPrefix}/${props.objectId}/revoke-sign`, { data: { nodeId: node.id } });
    if (res.code === 200) { ElMessage.success("签署已撤销"); await loadFlow(); emit('refreshed'); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

// 选择签署人
const checkerDialogVisible = ref(false);
const signingUsers = ref<any[]>([]);
const selectedChecker = ref<any>(null);
const checkerTargetNode = ref<any>(null);

async function showCheckerDialog(node: any) {
  checkerTargetNode.value = node; selectedChecker.value = null;
  try {
    const r = await http.get<any>(`${props.apiPrefix}/signing-users`);
    if (r.code === 200) signingUsers.value = r.data.items || [];
  } catch { signingUsers.value = []; }
  checkerDialogVisible.value = true;
}

async function handleChooseCheckerSubmit() {
  const node = checkerTargetNode.value; if (!node || !selectedChecker.value) return;
  try {
    const res = await http.request<any>("put", `${props.apiPrefix}/${props.objectId}/choose-checker`, { data: { nodeId: node.id, checker: selectedChecker.value.account } });
    if (res.code === 200) { ElMessage.success("签署人已更新"); checkerDialogVisible.value = false; await loadFlow(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

// 节点属性
const nodePropsVisible = ref(false);
const nodePropsData = ref<any>({});
const nodePropsFields = ref<any[]>([]);

async function loadNodePropsConfig() {
  try {
    const r = await http.get<any>("/api/ACLN", { params: { tableName: "AFLOWN", pageSize: 200 } });
    if (r.code === 200) {
      nodePropsFields.value = (r.data.items || [])
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          name: ((c.columnname || "")[0]?.toLowerCase() + (c.columnname || "").slice(1)) || "",
          label: c.chname || c.columnname || ""
        }));
    }
  } catch { nodePropsFields.value = []; }
}

function showNodeProps(node: any) {
  nodePropsData.value = node;
  if (nodePropsFields.value.length === 0) loadNodePropsConfig();
  nodePropsVisible.value = true;
}

async function handleDeleteFlow() {
  await ElMessageBox.confirm("确认删除审批流程？", "删除确认", { type: "warning" });
  try {
    const res = await http.request<any>("delete", `${props.apiPrefix}/${props.objectId}/flow`);
    if (res.code === 200) { ElMessage.success("流程已删除"); flowData.flow = null; flowData.nodes = []; emit('refreshed'); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

// 节点属性值转中文
const nodeStateMap: Record<string,string> = { 'PDM_FLOWNODESTATE1':'待签署', 'PDM_FLOWNODESTATE2':'已签署', 'PDM_FLOWNODESTATE3':'已退回' };

function formatNodeProp(name: string, val: any): string {
  if (val === null || val === undefined) return '-';
  // 账号字段 → 中文姓名
  if (['checker', 'realyChecker', 'creator'].includes(name)) {
    return props.userMap[String(val)] || String(val);
  }
  // 布尔字段
  if (['haveTask', 'isCanSelect', 'isTemplete', 'isPublic', 'isHaveObject'].includes(name)) {
    return val === true || val === 'True' || val === 1 ? '是' : '否';
  }
  // 节点状态
  if (name === 'fNodeState') return nodeStateMap[String(val)] || String(val);
  // 流程状态
  if (name === 'flowState') return flowStateMap[String(val)] || String(val);
  // 日期字段
  if (typeof val === 'string' && val.includes('T')) return val.split('T')[0];
  return String(val);
}

// 组件挂载时自动加载流程
onMounted(() => { loadFlow(); });

// 暴露 loadFlow 供父组件刷新
defineExpose({ loadFlow });
</script>

<style scoped>
.text-center{text-align:center}.py-4{padding-top:16px;padding-bottom:16px}
.mb-2{margin-bottom:8px}.mb-3{margin-bottom:12px}.mb-4{margin-bottom:16px}
.flex{display:flex}.justify-end{justify-content:flex-end}.gap-2{gap:8px}
.text-base{font-size:15px}.font-medium{font-weight:500}.text-gray-400{color:#9ca3af}
</style>
