<template>
  <div class="designer-container">
    <!-- Top bar -->
    <div class="designer-header">
      <div class="flex items-center gap-3">
        <el-button @click="goBack" link>
          <span class="text-base font-medium">← {{ flowName || '流程设计' }}</span>
        </el-button>
        <el-tag v-if="flowInfo" :type="flowInfo.templeteState==='PDM_STATE1'?'info':'success'" size="small">
          {{ flowInfo.templeteState==='PDM_STATE1'?'编辑中':'已发布' }}
        </el-tag>
      </div>
      <div class="flex gap-2">
        <el-button v-if="isEditable" type="primary" @click="handleAddNode">新增节点</el-button>
        <el-button v-if="isEditable" type="warning" :disabled="flowNodes.length<2" @click="handleAutoLayout">自动排列</el-button>
        <el-button v-if="flowInfo?.templeteState==='PDM_STATE1'" type="success" @click="handlePublish(true)">发布</el-button>
        <el-button v-if="flowInfo?.templeteState!=='PDM_STATE1'" type="info" @click="handlePublish(false)">取消发布</el-button>
      </div>
    </div>

    <!-- Main area -->
    <div class="designer-main">
      <div class="canvas-area">
        <div v-if="flowNodes.length===0" class="empty-state">
          <el-empty description="暂无节点，请点击 [新增节点] 开始设计流程">
            <el-button type="primary" @click="handleAddNode" :disabled="!isEditable">新增节点</el-button>
          </el-empty>
        </div>
        <VueFlow
          v-else
          :nodes="flowNodes"
          :edges="flowEdges"
          :node-types="nodeTypes"
          :default-viewport="{ x: 0, y: 0, zoom: 1 }"
          :min-zoom="0.3"
          :max-zoom="2"
          :snap-to-grid="true"
          :snap-grid="[15,15]"
          :nodes-draggable="isEditable"
          fit-view-on-init
          @node-click="onNodeClick"
          @nodes-change="onNodesChange"
        >
          <Background :gap="20" />
          <Controls position="bottom-right" />
          <template #node-custom="nodeProps">
            <FlowNode :data="nodeProps.data" :selected="selectedNodeId===nodeProps.data.id" />
          </template>
        </VueFlow>
      </div>

      <!-- Right panel: node editor (ACLN driven) -->
      <div class="panel-area" v-if="selectedNode">
        <div class="panel-header">
          <span class="font-medium">节点属性</span>
          <el-button link @click="selectedNode=null; selectedNodeId=null">✕</el-button>
        </div>
        <div class="panel-body">
          <el-form :model="nodeForm" label-width="90px" size="small">
            <template v-for="f in nodeEditFields" :key="f.columnname">
              <el-form-item :label="f.chname" :rules="f.isnotnull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[]">
                <!-- 节点序号：只读 -->
                <el-input-number v-if="f.columnname==='fNodeNo'" v-model="nodeForm.fNodeNo" :min="1" :disabled="true" style="width:100%" />
                <!-- 审核人：AUSR 下拉 -->
                <el-select v-else-if="f.columnname==='checker'" v-model="nodeForm.checker" clearable filterable style="width:100%" :disabled="!isEditable || f.isreadonly">
                  <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
                </el-select>
                <!-- 审核角色：AROL 下拉 -->
                <el-select v-else-if="f.columnname==='checkRole'" v-model="nodeForm.checkRole" clearable filterable style="width:100%" :disabled="!isEditable || f.isreadonly">
                  <el-option v-for="r in arolList" :key="r.roleCode" :label="r.roleName||r.roleCode" :value="r.roleCode" />
                </el-select>
                <!-- 节点事件：ADIC(节点事件) 下拉 -->
                <el-select v-else-if="f.columnname==='fNodeEvent'" v-model="nodeForm.fNodeEvent" clearable filterable style="width:100%" :disabled="!isEditable || f.isreadonly">
                  <el-option v-for="d in dicNodeEvent" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
                </el-select>
                <!-- 任务ID：PTASK 下拉 -->
                <el-select v-else-if="f.columnname==='fNodeTask'" v-model="nodeForm.fNodeTask" clearable filterable style="width:100%" :disabled="!isEditable || f.isreadonly || !nodeForm.haveTask">
                  <el-option v-for="t in ptaskList" :key="t.id" :label="t.taskDesc||t.taskCode||('任务#'+t.id)" :value="t.id" />
                </el-select>
                <!-- 开关类 -->
                <el-switch v-else-if="f.columnname==='isCanSelect'||f.columnname==='haveTask'" v-model="nodeForm[f.columnname]" :disabled="!isEditable || f.isreadonly" />
                <!-- 文本域 -->
                <el-input v-else-if="f.columnname==='remark'" v-model="nodeForm[f.columnname]" type="textarea" :rows="3" :disabled="!isEditable || f.isreadonly" />
                <!-- 默认文本输入 -->
                <el-input v-else v-model="nodeForm[f.columnname]" :disabled="!isEditable || f.isreadonly" />
              </el-form-item>
            </template>
          </el-form>
        </div>
        <div class="panel-footer" v-if="isEditable">
          <el-button type="primary" size="small" @click="handleSaveNode" :loading="savingNode">保存</el-button>
          <el-button type="danger" size="small" @click="handleDeleteNode">删除节点</el-button>
        </div>
      </div>
      <div class="panel-area panel-empty" v-else>
        <el-empty description="点击节点查看属性" :image-size="80" />
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "FlowTemplateDesign" });
import { ref, reactive, computed, onMounted, markRaw } from "vue";
import { useRouter, useRoute } from "vue-router";
import { ElMessage, ElMessageBox } from "element-plus";
import { VueFlow } from "@vue-flow/core";
import { Background } from "@vue-flow/background";
import { Controls } from "@vue-flow/controls";
import type { Node, Edge } from "@vue-flow/core";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import FlowNode from "../components/FlowNode.vue";
import { getById, getNodes, createNode, updateNode, deleteNode, reorderNodes, publish, type AflowDto, type AflownDto } from "@/api/aflow";

const router = useRouter();
const route = useRoute();

const flowId = Number(route.query.id);
const flowName = ref(route.query.name as string || '');
const flowInfo = ref<AflowDto | null>(null);
const isEditable = computed(() => flowInfo.value?.templeteState === 'PDM_STATE1');

// === Reference data ===
const ausrList = ref<any[]>([]);
const ausrMap = computed(() => { const m: Record<string,string>={}; ausrList.value.forEach((u:any)=>m[u.account]=u.accountName||u.account); return m; });
const arolList = ref<any[]>([]);
const dicNodeEvent = ref<any[]>([]);
const ptaskList = ref<any[]>([]);

async function loadRefData() {
  const [ausrR, arolR, dicR, ptaskR] = await Promise.all([
    http.get<any>("/api/AUSR?pageSize=9999"),
    http.get<any>("/api/AROL?pageSize=9999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=流程节点事件"),
    http.get<any>("/api/PTASK?pageSize=9999&taskClass=PDM_TASKNEME8"),
  ]);
  if (ausrR.code === 200) ausrList.value = ausrR.data.items || [];
  if (arolR.code === 200) arolList.value = arolR.data.items || [];
  if (dicR.code === 200) dicNodeEvent.value = dicR.data.items || [];
  if (ptaskR.code === 200) {
    // 前端过滤 ISCOMPLETE!=1（后端没过滤的话）
    ptaskList.value = (ptaskR.data.items || []).filter((t: any) => t.isComplete != 1);
  }
}

// === ACLN-driven node edit fields ===
const nodeEditFields = ref<any[]>([]);

async function loadNodeTableConfig() {
  try {
    const res = await http.get<any>("/api/AFLOW/node-table-config");
    if (res.code === 200) {
      const raw = Array.isArray(res.data) ? res.data : (res.data?.columns || []);
      // 排除不可见字段（如 FNodeState）和系统字段
      nodeEditFields.value = raw
        .filter((c: any) => {
          const cn = (c.columnname || '').toLowerCase();
          return c.isvisable && !['id','flowid','creator','createdate','realychecker','checkerresult','checkerdesc','checkdate'].includes(cn);
        })
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          ...c,
          columnname: camelName(c.columnname || ''),
          chname: c.chname,
          isreadonly: c.isreadonly,
          isnotnull: c.isnotnull || c.isNotNull || false,
        }));
    }
  } catch { nodeEditFields.value = []; }
}

// === Vue Flow ===
const flowNodes = ref<Node[]>([]);
const flowEdges = ref<Edge[]>([]);
const nodeTypes = { custom: markRaw(FlowNode) };
const selectedNodeId = ref<number | null>(null);

const nodesData = ref<AflownDto[]>([]);
const selectedNode = ref<AflownDto | null>(null);
const nodeForm = reactive<any>({});
const savingNode = ref(false);

function goBack() { router.push("/system/flowtemplate"); }

async function loadFlow() {
  const res = await getById(flowId);
  if (res.code === 200) {
    flowInfo.value = res.data;
    flowName.value = flowInfo.value?.flowName || '';
  }
}

async function loadNodes() {
  const res = await getNodes(flowId);
  if (res.code === 200) {
    nodesData.value = res.data || [];
    buildFlowGraph();
  }
}

function buildFlowGraph() {
  const nodes: Node[] = nodesData.value.map((n, i) => ({
    id: `node-${n.id}`,
    type: 'custom',
    position: { x: 300, y: i * 100 + 20 },
    data: {
      id: n.id, fNodeNo: n.fNodeNo, fNodeName: n.fNodeName,
      fNodeState: n.fNodeState, checker: n.checker, checkerName: ausrMap.value[n.checker||''] || n.checker || '', checkRole: n.checkRole,
      isCanSelect: n.isCanSelect, haveTask: n.haveTask,
      fNodeEvent: n.fNodeEvent, remark: n.remark,
    },
    draggable: isEditable.value,
  }));

  const edges: Edge[] = [];
  for (let i = 0; i < nodes.length - 1; i++) {
    edges.push({
      id: `edge-${i}`, source: nodes[i].id, target: nodes[i + 1].id,
      type: 'smoothstep', animated: true,
      style: { stroke: '#b0b0b0', strokeWidth: 2 },
    });
  }
  flowNodes.value = nodes;
  flowEdges.value = edges;
}

function onNodeClick({ node }: { node: Node }) {
  selectedNodeId.value = node.data.id;
  const nd = nodesData.value.find(n => n.id === node.data.id);
  if (nd) {
    selectedNode.value = nd;
    nodeForm.fNodeNo = nd.fNodeNo;
    nodeForm.fNodeName = nd.fNodeName || '';
    nodeForm.checker = nd.checker || '';
    nodeForm.checkRole = nd.checkRole || '';
    nodeForm.fNodeEvent = nd.fNodeEvent || '';
    nodeForm.fNodeTask = nd.fNodeTask ?? null;
    nodeForm.isCanSelect = nd.isCanSelect ?? false;
    nodeForm.haveTask = nd.haveTask ?? false;
    nodeForm.remark = nd.remark || '';
  }
}

async function onNodesChange(changes: any[]) {
  if (!isEditable.value) return;
  for (const change of changes) {
    if (change.type === 'position' && change.position) {
      const sorted = [...flowNodes.value].sort((a, b) => a.position.y - b.position.y);
      const ids = sorted.map(n => Number(String(n.id).replace('node-', '')));
      const changed = ids.some((id, i) => {
        const nd = nodesData.value.find(n => n.id === id);
        return nd && nd.fNodeNo !== i + 1;
      });
      if (changed) {
        await reorderNodes(flowId, ids);
        await loadNodes();
        if (selectedNode.value) {
          const still = nodesData.value.find(n => n.id === selectedNode.value!.id);
          if (still) { selectedNode.value = still; nodeForm.fNodeNo = still.fNodeNo; }
        }
      }
      break;
    }
  }
}

async function handleAddNode() {
  const res = await createNode(flowId, { fNodeName: `节点${nodesData.value.length + 1}` });
  if (res.code === 200) {
    ElMessage.success("节点已添加");
    await loadFlow(); await loadNodes();
  } else ElMessage.error(res.message);
}

async function handleSaveNode() {
  if (!selectedNode.value || !isEditable.value) return;
  savingNode.value = true;
  try {
    const nodeId = selectedNode.value.id;
    const payload: any = {};
    payload.FNodeName = nodeForm.fNodeName || '';
    payload.Checker = nodeForm.checker || '';
    payload.CheckRole = nodeForm.checkRole || '';
    payload.FNodeEvent = nodeForm.fNodeEvent || '';
    payload.FNodeTask = nodeForm.haveTask ? (nodeForm.fNodeTask ?? null) : null;
    payload.IsCanSelect = nodeForm.isCanSelect ?? false;
    payload.HaveTask = nodeForm.haveTask ?? false;
    payload.Remark = nodeForm.remark || '';
    // FNodeNo 不传，由后端自动管理

    const res = await updateNode(flowId, nodeId, payload);
    if (res.code === 200) {
      ElMessage.success("节点已保存");
      await loadNodes();
      const nd = nodesData.value.find(n => n.id === nodeId);
      if (nd) selectedNode.value = nd;
    } else ElMessage.error(res.message);
  } finally { savingNode.value = false; }
}

async function handleDeleteNode() {
  if (!selectedNode.value) return;
  await ElMessageBox.confirm(`确定删除节点 "${selectedNode.value.fNodeName}"?`, "删除确认", { type: "warning" });
  const res = await deleteNode(flowId, selectedNode.value.id);
  if (res.code === 200) {
    ElMessage.success("节点已删除，序号已重排");
    selectedNode.value = null; selectedNodeId.value = null;
    await loadFlow(); await loadNodes();
  } else ElMessage.error(res.message);
}

function handleAutoLayout() {
  if (!isEditable.value) return;
  flowNodes.value = flowNodes.value.map((n, i) => ({ ...n, position: { x: 300, y: i * 100 + 20 } }));
  const ids = flowNodes.value.map(n => Number(String(n.id).replace('node-', '')));
  reorderNodes(flowId, ids).then(() => loadNodes());
}

async function handlePublish(isPublic: boolean) {
  const action = isPublic ? "发布" : "取消发布";
  await ElMessageBox.confirm(`确定${action}此流程模板?`, `${action}确认`, { type: "warning" });
  const res = await publish(flowId, isPublic);
  if (res.code === 200) { ElMessage.success(`${action}成功`); await loadFlow(); }
  else ElMessage.error(res.message);
}

onMounted(async () => {
  await Promise.all([loadFlow(), loadRefData(), loadNodeTableConfig()]);
  await loadNodes();
});
</script>

<style scoped>
.designer-container {
  display: flex; flex-direction: column;
  height: calc(100vh - 86px);
  margin: -16px; background: #f5f7fa;
  overflow: hidden;
}
.designer-header {
  display: flex; justify-content: space-between; align-items: center;
  padding: 8px 20px; background: #fff; border-bottom: 1px solid #e4e7ed; flex-shrink: 0;
}
.designer-main { display: flex; flex: 1; overflow: hidden; min-height: 0; }
.canvas-area {
  flex: 1; position: relative; background: #fff;
  margin: 8px; border-radius: 8px; border: 1px solid #e4e7ed; overflow: hidden;
}
.canvas-area :deep(.vue-flow) { height: 100%; }
.canvas-area :deep(.vue-flow__background) { background-color: #fafafa; }
.empty-state { display: flex; align-items: center; justify-content: center; height: 100%; width: 100%; }
.panel-area {
  width: 340px; flex-shrink: 0; background: #fff;
  margin: 8px 8px 8px 0; border-radius: 8px; border: 1px solid #e4e7ed;
  display: flex; flex-direction: column; overflow: hidden;
}
.panel-empty { justify-content: center; align-items: center; }
.panel-header { display: flex; justify-content: space-between; align-items: center; padding: 14px 16px; border-bottom: 1px solid #e4e7ed; }
.panel-body { flex: 1; padding: 16px; overflow-y: auto; }
.panel-footer { display: flex; gap: 12px; padding: 14px 16px; border-top: 1px solid #e4e7ed; }
.flex{display:flex}.items-center{align-items:center}.gap-3{gap:12px}.gap-2{gap:8px}
.text-base{font-size:16px}.font-medium{font-weight:500}
</style>
