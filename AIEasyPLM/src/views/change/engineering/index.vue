<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="变更单号/名称/简述/申请人/责任人" clearable @keyup.enter="handleSearch" style="width:320px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">{{ route.meta.title || '工程变更' }}</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="s=>selectedRows=s" row-key="id">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnname" :prop="col.columnname"
          :label="col.chname" :min-width="col.colwidth||100" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnname==='state'" :type="stateType(row.state)" size="small">
              {{ stateMap[row.state]||row.state||'-' }}
            </el-tag>
            <el-tag v-else-if="col.columnname==='isComplete'" :type="row.isComplete?'success':'info'" size="small">
              {{ row.isComplete?'已完成':'进行中' }}
            </el-tag>
            <span v-else-if="col.columnname==='changeType'">{{ dicChangeTypeMap[row.changeType]||row.changeType||'-' }}</span>
            <span v-else-if="col.columnname==='changeCauseType'">{{ dicChangeCauseMap[row.changeCauseType]||row.changeCauseType||'-' }}</span>
            <span v-else-if="col.columnname==='changeLevel'">{{ dicChangeLevelMap[row.changeLevel]||row.changeLevel||'-' }}</span>
            <span v-else-if="col.columnname==='changePerson'||col.columnname==='dutyPerson'||col.columnname==='creator'">
              {{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}
            </span>
            <span v-else-if="isDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnname] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="200" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleDetail(row)">详情</el-button>
            <el-button link type="warning" size="small" @click="handleEdit(row)" :disabled="row.state!=='PDM_STATE1'&&row.state!=='PDM_STATE2'">编辑</el-button>
            <el-button link type="danger" size="small" @click="handleDelete(row)" :disabled="!!row.flowCode||row.state!=='PDM_STATE1'">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div class="mt-4 flex justify-end">
        <el-pagination v-model:current-page="pagination.page" v-model:page-size="pagination.pageSize"
          :page-sizes="[20,50,100]" :total="pagination.total"
          layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>

    <!-- Edit Dialog -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑变更单':'新增变更单'" width="650px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="110px">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-select v-if="f.columnname==='changeType'" v-model="form.changeType" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicChangeType" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='changeCauseType'" v-model="form.changeCauseType" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicChangeCause" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='changeLevel'" v-model="form.changeLevel" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicChangeLevel" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='state'" v-model="form.state" style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicState" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='changePerson'||f.columnname==='dutyPerson'"
              v-model="form[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-date-picker v-else-if="isDateField(f.columnname)" v-model="form[f.columnname]" type="date" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else-if="f.columnname==='remark'||f.columnname==='changeDesc'" v-model="form[f.columnname]" type="textarea" :rows="3" :readonly="f.isreadonly" />
            <el-switch v-else-if="f.columnname==='isComplete'" v-model="form.isComplete" :disabled="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <ReColumnSetting v-model:visible="showColSetting" api-prefix="/api/CHNG" @changed="loadTableConfig" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ChangeEngineering" });
import { ref, reactive, computed, onMounted, onActivated } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { useRouter, useRoute } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";
import { getTableConfig, getList, create, update, remove, type ChngDto } from "@/api/chng";

const router = useRouter();
const route = useRoute();
const loading = ref(false);
const tableData = ref<ChngDto[]>([]);
const selectedRows = ref<ChngDto[]>([]);
const defaultChangeType = (route.meta.changeType as string) || "PDM_CHANGE_TYPE3";
const filter = reactive({ keyword: "", changeType: defaultChangeType });
const PS_KEY = "chng_pageSize";
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });
const tableConfig = ref<any[]>([]);
const visibleColumns = computed(() => [...tableConfig.value].sort((a, b) => a.displayindex - b.displayindex).filter(c => c.isvisable));

// 用户列表
const ausrList = ref<any[]>([]);
const ausrMap = ref<Record<string, string>>({});
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";

async function loadAusr() {
  const r = await http.get<any>("/api/AUSR?pageSize=9999");
  if (r.code === 200) {
    ausrList.value = r.data.items || [];
    const m: Record<string, string> = {};
    ausrList.value.forEach((u: any) => m[u.account] = u.accountName || u.account);
    ausrMap.value = m;
  }
}

// 字典
const dicChangeType = ref<any[]>([]);
const dicChangeCause = ref<any[]>([]);
const dicChangeLevel = ref<any[]>([]);
const dicState = ref<any[]>([]);
const dicChangeTypeMap = computed(() => { const m: Record<string, string> = {}; dicChangeType.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const dicChangeCauseMap = computed(() => { const m: Record<string, string> = {}; dicChangeCause.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const dicChangeLevelMap = computed(() => { const m: Record<string, string> = {}; dicChangeLevel.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const stateMap = computed(() => { const m: Record<string, string> = {}; dicState.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });

async function loadDic() {
  const [r1, r2, r3, r4] = await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=变更类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=变更原因类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=生命周期状态"),
  ]);
  if (r1.code === 200) dicChangeType.value = r1.data.items || [];
  if (r2.code === 200) dicChangeCause.value = r2.data.items || [];
  if (r3.code === 200) dicChangeLevel.value = r3.data.items || [];
  if (r4.code === 200) dicState.value = r4.data.items || [];
}

function stateType(s: string) {
  const m: Record<string, string> = { PDM_STATE1: "info", PDM_STATE2: "warning", PDM_STATE3: "", PDM_STATE4: "success", PDM_STATE5: "danger" };
  return m[s] || "info";
}

const dateFields = new Set(["startDate", "endDate", "createDate", "StartDate", "EndDate", "CreateDate"]);
function isDateCol(name: string) { return dateFields.has(name); }
function isDateField(name: string) {
  return name === "startDate" || name === "endDate";
}

// Table config
async function loadTableConfig() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      const raw = Array.isArray(res.data) ? res.data : (res.data?.columns || res.data?.items || []);
      tableConfig.value = raw.map((c: any) => ({
        ...c,
        columnname: ((c.columnname || c.columnName || c.ColumnName) || '')[0]?.toLowerCase() + ((c.columnname || c.columnName || c.ColumnName) || '').slice(1),
        isvisable: c.isvisable ?? c.isVisable ?? c.IsVisable ?? true,
        displayindex: c.displayindex ?? c.displayIndex ?? c.DisplayIndex ?? 0
      }));
    }
  } catch { tableConfig.value = []; }
}

async function fetchData() {
  loading.value = true;
  try {
    const res = await getList({ page: pagination.page, pageSize: pagination.pageSize, keyword: filter.keyword || undefined, changeType: filter.changeType || undefined });
    if (res.code === 200) { tableData.value = (res.data.items || []).map(toCamelKeys); pagination.total = res.data.total; }
  } finally { loading.value = false; }
}

function handleSearch() { pagination.page = 1; fetchData(); }
function handlePageChange() { fetchData(); }
function handleSizeChange() { pagination.page = 1; localStorage.setItem(PS_KEY, String(pagination.pageSize)); fetchData(); }
function handleReset() { filter.keyword = ""; filter.changeType = defaultChangeType; handleSearch(); }

// Edit dialog
const dialogVisible = ref(false);
const isEdit = ref(false);
const submitLoading = ref(false);
const formRef = ref<FormInstance>();
const editingId = ref(0);
const editFields = ref<any[]>([]);

const now = new Date();
const pad = (n: number) => String(n).padStart(2, '0');
const todayStr = now.getFullYear() + '-' + pad(now.getMonth() + 1) + '-' + pad(now.getDate());
const endDateStr = (() => {
  const d = new Date(now); d.setDate(d.getDate() + 7);
  return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate());
})();

const initForm = (): any => {
  const code = 'ECR' + now.getFullYear().toString().slice(2) + pad(now.getMonth() + 1) + pad(now.getDate()) + pad(now.getHours()) + pad(now.getMinutes()) + pad(now.getSeconds());
  return {
    changeCode: code, changeName: "", changeDesc: "", changeCauseType: "PDM_CHANGECAUSE_TYPE1",
    changeType: defaultChangeType, changeLevel: "PDM_CHANGELEVEL_TYPE3",
    changePerson: currentAccount, dutyPerson: currentAccount,
    startDate: todayStr + "T00:00:00", endDate: endDateStr + "T00:00:00",
    changePosition: "", state: "PDM_STATE1", isComplete: false, remark: "", changeResult: ""
  };
};
const form = reactive<any>(initForm());

function editRules(f: any) { return f.isnotnull ? [{ required: true, message: f.chname + "不能为空", trigger: "blur" }] : []; }

async function loadEditFields() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      const allCols = (res.data.columns || []).filter((c: any) => {
        const cn = (c.columnname || '').toLowerCase();
        return cn !== 'id' && cn !== 'creator' && cn !== 'createdate' && cn !== 'flowcode';
      });
      editFields.value = allCols.filter((c: any) => !c.isreadonly || (c.columnname || '').toLowerCase() === 'changecode')
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          ...c, columnname: camelName(c.columnname || ''), chname: c.chname, isreadonly: c.isreadonly, isnotnull: c.isnotnull || c.isNotNull || false,
          defaultValue: c.defaultValue
        }));
    }
  } catch { editFields.value = []; }
}

function handleCreate() {
  isEdit.value = false;
  Object.assign(form, initForm());
  dialogVisible.value = true;
}

function handleEdit(row: ChngDto) {
  isEdit.value = true;
  editingId.value = row.id;
  Object.assign(form, toCamelKeys(row));
  dialogVisible.value = true;
}

function resetForm() { formRef.value?.resetFields(); }

function toPascalKeys(obj: any): any {
  const r: any = {};
  for (const k of Object.keys(obj)) {
    const pk = k[0]?.toUpperCase() + k.slice(1);
    r[pk] = obj[k];
  }
  return r;
}

async function handleSubmit() {
  const ok = await formRef.value?.validate().catch(() => false); if (!ok) return;
  submitLoading.value = true;
  try {
    const payload: any = toPascalKeys({ ...form });
    // 新增时填充 ACLN 默认值
    if (!isEdit.value) {
      const cfgRes = await getTableConfig();
      if (cfgRes.code === 200) {
        const cols = (cfgRes.data.columns || []);
        for (const col of cols) {
          const camelCol = camelName(col.columnname || '');
          if (col.defaultValue && !payload[camelCol] && form[camelCol] === undefined) {
            payload[camelCol] = col.defaultValue;
          }
        }
        // 同样填充 form 中空值
        for (const col of cols) {
          const camelCol = camelName(col.columnname || '');
          if (!form[camelCol] && col.defaultValue) {
            form[camelCol] = col.defaultValue;
            payload[col.columnname || camelCol] = col.defaultValue;
          }
        }
      }
    }

    if (isEdit.value) {
      delete payload.Id; delete payload.ChangeCode; delete payload.Creator; delete payload.CreateDate; delete payload.FlowCode;
      const res = await update(editingId.value, payload);
      if (res.code === 200) { ElMessage.success("修改成功"); dialogVisible.value = false; fetchData(); }
      else ElMessage.error(res.message);
    } else {
      const res = await create(payload);
      if (res.code === 200) { ElMessage.success("新增成功"); dialogVisible.value = false; fetchData(); }
      else ElMessage.error(res.message);
    }
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { submitLoading.value = false; }
}

async function handleDelete(row: ChngDto) {
  if (row.flowCode) { ElMessage.warning("当前变更单已执行审批流程，不能删除"); return; }
  if (row.state !== "PDM_STATE1") { ElMessage.warning("当前变更单状态不允许删除"); return; }
  await ElMessageBox.confirm(`确定删除变更单 "${row.changeName || row.changeCode}"?`, "删除确认", { type: "warning" });
  const res = await remove(row.id);
  if (res.code === 200) { ElMessage.success("删除成功"); fetchData(); } else ElMessage.error(res.message);
}

async function handleBatchDelete() {
  if (!selectedRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 条记录?`, "批量删除", { type: "warning" });
  let success = 0, fail = 0;
  for (const r of selectedRows.value) {
    if (r.flowCode || r.state !== "PDM_STATE1") { fail++; continue; }
    const res = await remove(r.id);
    if (res.code === 200) success++; else fail++;
  }
  ElMessage.success(`删除成功 ${success} 条${fail > 0 ? `，${fail} 条失败` : ''}`);
  selectedRows.value = [];
  fetchData();
}

async function handleDetail(row: ChngDto) {
  router.push({ path: "/change/engineering-detail", query: { id: row.id } });
}

const showColSetting = ref(false);

onMounted(() => { loadTableConfig(); loadAusr(); loadDic(); fetchData(); });
// keepAlive 下切换页签时重新按 changeType 加载
onActivated(() => {
  const ct = (route.meta.changeType as string) || "PDM_CHANGE_TYPE3";
  if (filter.changeType !== ct) { filter.changeType = ct; fetchData(); }
});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}.mb-2{margin-bottom:8px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
</style>
