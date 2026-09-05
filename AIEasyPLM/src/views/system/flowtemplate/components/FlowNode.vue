<template>
  <div class="flow-node" :class="{ selected: selected }">
    <div class="node-index">{{ data.fNodeNo }}</div>
    <div class="node-body">
      <div class="node-row1">
        <span class="node-name">{{ data.fNodeName || '未命名节点' }}</span>
        <span v-if="data.checkerName" class="node-checker">👤 {{ data.checkerName }}</span>
        <span v-else class="node-nochecker">未指定</span>
      </div>
      <div class="node-tags">
        <el-tag v-if="data.isCanSelect" type="warning" size="small">可选</el-tag>
        <el-tag v-if="data.haveTask" type="primary" size="small">有任务</el-tag>
        <el-tag :type="stateType" size="small">{{ stateLabel }}</el-tag>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed } from "vue";

const props = defineProps<{
  data: {
    id: number;
    fNodeNo: number;
    fNodeName?: string;
    fNodeState?: string;
    checker?: string;
    checkerName?: string;
    checkRole?: string;
    isCanSelect?: boolean;
    haveTask?: boolean;
    fNodeEvent?: string;
    remark?: string;
  };
  selected?: boolean;
}>();

const stateType = computed(() => {
  switch (props.data.fNodeState) {
    case "PDM_FLOWNODESTATE2": return "warning";
    case "PDM_FLOWNODESTATE3": return "danger";
    case "0": return "info";
    default: return "";
  }
});

const stateLabel = computed(() => {
  switch (props.data.fNodeState) {
    case "PDM_FLOWNODESTATE2": return "处理中";
    case "PDM_FLOWNODESTATE3": return "退回";
    case "0": return "初始";
    default: return props.data.fNodeState || "未知";
  }
});
</script>

<style scoped>
.flow-node {
  display: flex;
  align-items: stretch;
  background: #fff;
  border: 2px solid #dcdfe6;
  border-radius: 8px;
  width: 260px;
  cursor: pointer;
  transition: all 0.2s;
  box-shadow: 0 1px 3px rgba(0,0,0,0.08);
  overflow: hidden;
}
.flow-node:hover { border-color: #409eff; box-shadow: 0 2px 8px rgba(64,158,255,0.2); }
.flow-node.selected { border-color: #409eff; box-shadow: 0 2px 12px rgba(64,158,255,0.35); background: #ecf5ff; }
.node-index {
  display: flex; align-items: center; justify-content: center;
  width: 36px; min-width: 36px; background: #f0f2f5;
  font-size: 16px; font-weight: 700; color: #909399;
}
.flow-node.selected .node-index { background: #409eff; color: #fff; }
.node-body { padding: 8px 12px; display: flex; flex-direction: column; gap: 6px; flex: 1; min-width: 0; }
.node-row1 { display: flex; justify-content: space-between; align-items: center; gap: 8px; }
.node-name { font-size: 14px; font-weight: 600; color: #303133; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.node-checker { font-size: 12px; color: #409eff; white-space: nowrap; flex-shrink: 0; }
.node-nochecker { font-size: 12px; color: #c0c4cc; white-space: nowrap; flex-shrink: 0; }
.node-tags { display: flex; align-items: center; gap: 6px; flex-wrap: wrap; }
</style>
