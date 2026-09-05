<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="开始日期">
          <el-date-picker v-model="filter.startDate" type="date" value-format="YYYY-MM-DD" placeholder="开始日期" style="width:160px" />
        </el-form-item>
        <el-form-item label="结束日期">
          <el-date-picker v-model="filter.endDate" type="date" value-format="YYYY-MM-DD" placeholder="结束日期" style="width:160px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleQuery">查询</el-button>
          <el-button @click="handleExport" :disabled="!tableData.length">导出Excel</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">
          任务工作量统计
          <span class="text-sm text-gray-400 ml-2" v-if="filter.startDate||filter.endDate">
            【{{ filter.startDate || '...' }} ~ {{ filter.endDate || '...' }}】
          </span>
        </div>
        <div class="text-sm text-gray-500">
          共 {{ tableData.length }} 人，总工时 {{ totalManHour.toFixed(2) }}H
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @row-dblclick="handleDetail" highlight-current-row>
        <el-table-column type="index" label="#" width="50" />
        <el-table-column prop="userName" label="姓名" width="120" />
        <el-table-column prop="account" label="账号" width="120" />
        <el-table-column prop="taskCount" label="任务总数" width="100" align="center" sortable />
        <el-table-column prop="totalManHour" label="总工时(H)" width="120" align="center" sortable>
          <template #default="{row}">{{ row.totalManHour?.toFixed(2) }}</template>
        </el-table-column>
        <el-table-column prop="completedCount" label="已完成" width="90" align="center">
          <template #default="{row}">
            <el-tag size="small" type="success">{{ row.completedCount }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="inProgressCount" label="进行中" width="90" align="center">
          <template #default="{row}">
            <el-tag size="small" type="warning">{{ row.inProgressCount }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="notStartedCount" label="未开始" width="90" align="center">
          <template #default="{row}">
            <el-tag size="small" type="info">{{ row.notStartedCount }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="otherCount" label="其他" width="80" align="center">
          <template #default="{row}">
            <span v-if="row.otherCount">{{ row.otherCount }}</span>
            <span v-else class="text-gray-300">-</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="100" fixed="right">
          <template #default="{row}">
            <el-button link type="primary" size="small" @click="handleDetail(row)">明细</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <!-- 明细弹窗 -->
    <el-dialog v-model="detailVisible" :title="detailTitle" width="1000px" @open="loadDetail">
      <el-table :data="detailList" border stripe v-loading="detailLoading" max-height="500" size="small">
        <el-table-column type="index" label="#" width="40" />
        <el-table-column prop="taskName" label="任务名称" min-width="180" show-overflow-tooltip />
        <el-table-column prop="wbs" label="WBS" width="80" />
        <el-table-column label="任务类型" width="100">
          <template #default="{row:r}">{{ taskClassMap[r.taskClass]||r.taskClass||'-' }}</template>
        </el-table-column>
        <el-table-column label="等级" width="80">
          <template #default="{row:r}">{{ r.taskLevel?.replace('PDM_CHANGELEVEL_TYPE','Lv') }}</template>
        </el-table-column>
        <el-table-column prop="sender" label="派送人" width="90">
          <template #default="{row:r}">{{ userMap[r.sender]||r.sender||'-' }}</template>
        </el-table-column>
        <el-table-column prop="receiver" label="接收人" width="90">
          <template #default="{row:r}">{{ userMap[r.receiver]||r.receiver||'-' }}</template>
        </el-table-column>
        <el-table-column prop="manHour" label="工时" width="60" />
        <el-table-column prop="processDesc" label="进度" width="60" />
        <el-table-column label="状态" width="80">
          <template #default="{row:r}">
            <el-tag size="small" :type="r.state==='PDM_TASKSTATE5'?'success':r.state==='PDM_TASKSTATE2'?'warning':'info'">
              {{ taskStateMap[r.state]||r.state||'-' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="计划开始" width="100">
          <template #default="{row:r}">{{ r.setStartDate?.split('T')[0]||'-' }}</template>
        </el-table-column>
        <el-table-column label="计划完成" width="100">
          <template #default="{row:r}">{{ r.setCompleteDate?.split('T')[0]||'-' }}</template>
        </el-table-column>
        <el-table-column label="创建时间" width="100">
          <template #default="{row:r}">{{ r.createDate?.split('T')[0]||'-' }}</template>
        </el-table-column>
        <el-table-column prop="alsoFrom" label="来源" width="100">
          <template #default="{row:r}">{{ r.fromClass||'' }} {{ r.fromId||'' }}</template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="detailVisible=false">关闭</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProjectTaskStats" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage } from "element-plus";
import { http } from "@/utils/http";
import { getTaskWorkload, getTaskWorkloadDetail, type TaskWorkloadDto, type TaskDto } from "@/api/proj";

const loading = ref(false);
const tableData = ref<TaskWorkloadDto[]>([]);
const userMap = ref<Record<string,string>>({});
const taskClassMap: Record<string,string> = { 'PDM_TASKNEME7':'计划任务', 'PDM_TASKNEME2':'流程任务' };
const taskStateMap: Record<string,string> = { 'PDM_TASKSTATE1':'未开始', 'PDM_TASKSTATE2':'进行中', 'PDM_TASKSTATE3':'进行中', 'PDM_TASKSTATE4':'已完成', 'PDM_TASKSTATE5':'已完成' };

async function loadUserMap() {
  try {
    const r = await http.get<any>("/api/AUSR?pageSize=9999");
    if (r.code === 200) {
      const m: Record<string,string> = {};
      (r.data.items||[]).forEach((u: any) => m[u.account] = u.accountName || u.account);
      userMap.value = m;
    }
  } catch { /* ignore */ }
}

// 默认当月
const now = new Date();
const firstDay = `${now.getFullYear()}-${String(now.getMonth()+1).padStart(2,'0')}-01`;
const lastDay = `${now.getFullYear()}-${String(now.getMonth()+1).padStart(2,'0')}-${String(new Date(now.getFullYear(), now.getMonth()+1, 0).getDate()).padStart(2,'0')}`;

const filter = reactive({ startDate: firstDay, endDate: lastDay });

const totalManHour = computed(() =>
  tableData.value.reduce((s, r) => s + (r.totalManHour || 0), 0)
);

async function handleQuery() {
  loading.value = true;
  try {
    const res = await getTaskWorkload({
      startDate: filter.startDate || undefined,
      endDate: filter.endDate || undefined
    });
    if (res.code === 200) { tableData.value = res.data.items || []; }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "查询失败"); }
  finally { loading.value = false; }
}

// 明细弹窗
const detailVisible = ref(false);
const detailLoading = ref(false);
const detailList = ref<TaskDto[]>([]);
const detailTitle = ref("");
let currentDetailAccount = "";

function handleDetail(row: TaskWorkloadDto) {
  currentDetailAccount = row.account;
  detailTitle.value = `任务明细 — ${row.userName}【${filter.startDate} ~ ${filter.endDate}】`;
  detailVisible.value = true;
}

async function loadDetail() {
  if (!currentDetailAccount) return;
  detailLoading.value = true;
  try {
    const res = await getTaskWorkloadDetail({
      account: currentDetailAccount,
      startDate: filter.startDate || undefined,
      endDate: filter.endDate || undefined
    });
    if (res.code === 200) { detailList.value = res.data.items || []; }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "加载失败"); }
  finally { detailLoading.value = false; }
}

function handleExport() {
  // 导出为 CSV
  const header = ['姓名','账号','任务总数','总工时(H)','已完成','进行中','未开始','其他'];
  const rows = tableData.value.map(r => [
    r.userName, r.account, r.taskCount,
    (r.totalManHour || 0).toFixed(2), r.completedCount,
    r.inProgressCount, r.notStartedCount, r.otherCount
  ]);
  const csv = [header, ...rows].map(r => r.join(',')).join('\n');
  const BOM = '﻿';
  const blob = new Blob([BOM + csv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url; a.download = `任务工作量统计_${filter.startDate}_${filter.endDate}.csv`;
  a.click(); URL.revokeObjectURL(url);
  ElMessage.success("导出成功");
}

onMounted(() => { loadUserMap(); handleQuery(); });
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.ml-2{margin-left:8px}
.flex{display:flex}.justify-between{justify-content:space-between}.items-center{align-items:center}
.text-lg{font-size:18px}.font-medium{font-weight:500}.text-sm{font-size:13px}
.text-gray-400{color:#9ca3af}.text-gray-500{color:#6b7280}.text-gray-300{color:#d1d5db}
</style>
