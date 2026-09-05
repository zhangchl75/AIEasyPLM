<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="项目编号/名称/描述/负责人" clearable @keyup.enter="handleSearch" style="width:240px" />
        </el-form-item>
        <el-form-item label="项目分类">
          <el-select v-model="filter.projectClass" clearable placeholder="全部" style="width:160px" @change="handleSearch">
            <el-option v-for="d in dicProjectClass" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
          </el-select>
        </el-form-item>
        <el-form-item label="单据状态">
          <el-select v-model="filter.state" clearable placeholder="全部" style="width:140px" @change="handleSearch">
            <el-option v-for="d in dicState" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
          </el-select>
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">项目列表</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增项目</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="s=>selectedRows=s" row-key="id"
        @row-dblclick="handleRowDblclick">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnname" :prop="col.columnname"
          :label="col.chname" :min-width="col.colwidth||100" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnname==='isColse'" :type="row.isColse?'success':'info'" size="small">{{ row.isColse?'已结项':'进行中' }}</el-tag>
            <el-tag v-else-if="col.columnname==='state'" size="small" :type="stateType(row.state)">{{ stateName(row.state) }}</el-tag>
            <el-tag v-else-if="col.columnname==='projectLevel'" size="small" :type="levelType(row.projectLevel)">{{ levelMap[row.projectLevel]||row.projectLevel||'-' }}</el-tag>
            <el-tag v-else-if="col.columnname==='projectRisk'" size="small" :type="riskType(row.projectRisk)">{{ riskMap[row.projectRisk]||row.projectRisk||'-' }}</el-tag>
            <span v-else-if="col.columnname==='projectClass'">{{ projectClassMap[row.projectClass]||row.projectClass||'-' }}</span>
            <span v-else-if="col.columnname==='projectSchedule'">{{ projectScheduleMap[row.projectSchedule]||row.projectSchedule||'-' }}</span>
            <span v-else-if="col.columnname==='projectPreson'||col.columnname==='creator'">{{ userMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
            <span v-else-if="isDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnname] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="200" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleDetail(row)">详情</el-button>
            <el-button link type="primary" size="small" :disabled="row.state!=='PDM_STATE1'" @click="handleEdit(row)">编辑</el-button>
            <el-button link type="danger" size="small" :disabled="row.state!=='PDM_STATE1'" @click="handleDelete(row)">删除</el-button>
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑项目':'新增项目'" width="650px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="110px">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-select v-if="f.columnname==='projectLevel'" v-model="form.projectLevel" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicLevel" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectRisk'" v-model="form.projectRisk" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicLevel" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectClass'" v-model="form.projectClass" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicProjectClass" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectSchedule'" v-model="form.projectSchedule" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicProjectSchedule" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='state'" v-model="form.state" style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicState" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectPreson'" v-model="form.projectPreson" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in userList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-switch v-else-if="f.columnname==='isColse'" v-model="form.isColse" :disabled="f.isreadonly" active-text="已结项" inactive-text="进行中" />
            <el-date-picker v-else-if="isDateCol(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" :type="f.columnname==='projectCost'||f.columnname==='manHour'?'number':'text'" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <ReColumnSetting v-model:visible="showColSetting" api-prefix="/api/PROJ" @changed="loadTableConfig" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProjectList" });
import { ref, reactive, computed, onMounted } from "vue";
import { useRouter } from "vue-router";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";
import { getTableConfig, getList, create, update, remove, type ProjDto } from "@/api/proj";

const router = useRouter();
const loading = ref(false);
const tableData = ref<ProjDto[]>([]);
const selectedRows = ref<ProjDto[]>([]);
const filter = reactive({ keyword: "", projectClass: "", state: "" });
const PS_KEY = "proj_pageSize";
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });
const tableConfig = ref<any[]>([]);
const visibleColumns = computed(() => [...tableConfig.value].sort((a, b) => a.displayindex - b.displayindex).filter(c => c.isvisable));

// 字典数据
const dicProjectClass = ref<any[]>([]);
const dicState = ref<any[]>([]);
const dicLevel = ref<any[]>([]);
const dicProjectSchedule = ref<any[]>([]);
const levelMap = computed(() => { const m: Record<string,string> = {}; dicLevel.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const riskMap = computed(() => { const m: Record<string,string> = {}; dicLevel.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const projectClassMap = computed(() => { const m: Record<string,string> = {}; dicProjectClass.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const projectScheduleMap = computed(() => { const m: Record<string,string> = {}; dicProjectSchedule.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const userMap = computed(() => { const m: Record<string,string> = {}; userList.value.forEach((u: any) => m[u.account] = u.accountName || u.account); return m; });
const userList = ref<any[]>([]);

async function loadDic() {
  const [r1, r2, r3, r4, r5] = await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=项目类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=生命周期状态"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=项目进度状态"),
    http.get<any>("/api/AUSR?pageSize=9999"),
  ]);
  if (r1.code === 200) dicProjectClass.value = r1.data.items || [];
  if (r2.code === 200) dicState.value = r2.data.items || [];
  if (r3.code === 200) dicLevel.value = r3.data.items || [];
  if (r4.code === 200) dicProjectSchedule.value = r4.data.items || [];
  if (r5.code === 200) userList.value = r5.data.items || [];
}

function stateType(s: string) {
  if (s === 'PDM_STATE1') return 'info';
  if (s === 'PDM_STATE2' || s === 'PDM_STATE3') return 'warning';
  if (s === 'PDM_STATE4') return 'success';
  return '';
}
function stateName(s: string) {
  const found = dicState.value.find((d: any) => d.dicCode === s);
  return found?.dicName || s || '-';
}
function levelType(l: string) {
  if (l?.includes('TYPE1')) return 'danger';
  if (l?.includes('TYPE2')) return 'warning';
  if (l?.includes('TYPE3')) return 'info';
  return '';
}
function riskType(r: string) {
  if (r?.includes('TYPE1')) return 'danger';
  if (r?.includes('TYPE2')) return 'warning';
  if (r?.includes('TYPE3')) return 'info';
  return '';
}

const dateFields = new Set(["planStartDate", "planCompleteDate", "realyCompleteDate", "createDate", "updateDate",
  "PlanStartDate", "PlanCompleteDate", "RealyCompleteDate", "CreateDate", "UpdateDate"]);
function isDateCol(name: string) { return dateFields.has(name); }

async function loadTableConfig() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      const raw = Array.isArray(res.data) ? res.data : (res.data?.columns || res.data?.items || []);
      tableConfig.value = raw.map((c: any) => ({
        ...c,
        columnname: camelName(c.columnname || c.columnName || c.ColumnName || ''),
        isvisable: c.isvisable ?? c.isVisable ?? c.IsVisable ?? true,
        displayindex: c.displayindex ?? c.displayIndex ?? c.DisplayIndex ?? 0
      }));
    }
  } catch { tableConfig.value = []; }
}

async function fetchData() {
  loading.value = true;
  try {
    const params: any = { page: pagination.page, pageSize: pagination.pageSize };
    if (filter.keyword) params.keyword = filter.keyword;
    if (filter.projectClass) params.projectClass = filter.projectClass;
    if (filter.state) params.state = filter.state;
    const res = await getList(params);
    if (res.code === 200) { tableData.value = (res.data.items||[]).map(toCamelKeys); pagination.total = res.data.total; }
  } finally { loading.value = false; }
}

function handleSearch() { pagination.page = 1; fetchData(); }
function handlePageChange() { fetchData(); }
function handleSizeChange() { pagination.page = 1; localStorage.setItem(PS_KEY, String(pagination.pageSize)); fetchData(); }
function handleReset() { filter.keyword = ""; filter.projectClass = ""; filter.state = ""; handleSearch(); }

// Detail navigation
function handleDetail(row: ProjDto) {
  router.push({ name: "ProjectDetail", query: { id: row.id } });
}
function handleRowDblclick(row: ProjDto) {
  handleDetail(row);
}

// Edit dialog
const dialogVisible = ref(false); const isEdit = ref(false); const submitLoading = ref(false);
const formRef = ref<FormInstance>(); const editingId = ref(0);
const editFields = ref<any[]>([]);
const initForm = (): any => ({
  projectCode: "PJ" + new Date().toISOString().replace(/[^0-9]/g,'').slice(0,14), projectName: "", projectDesc: "", projectPreson: "",
  projectLevel: "PDM_CHANGELEVEL_TYPE3", projectRisk: "PDM_CHANGELEVEL_TYPE3",
  projectClass: "PDM_PROJECTSTATE1", projectSchedule: "PDM_PROJECTSTATE1",
  state: "PDM_STATE1", projectCost: null, manHour: null,
  planStartDate: null, planCompleteDate: null, realyCompleteDate: null,
  isColse: false, remark: ""
});
const form = reactive<any>(initForm());

function editRules(f: any) { return f.isnotnull || f.isNotNull ? [{ required: true, message: f.chname + "不能为空", trigger: "blur" }] : []; }

async function loadEditFields() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      const allCols = (res.data.columns || []).filter((c: any) => {
        const cn = (c.columnname || '').toLowerCase();
        return cn !== 'creator' && cn !== 'createdate' && cn !== 'updator' && cn !== 'updatedate'
          && cn !== 'fromobject' && cn !== 'fromid' && cn !== 'flowcode';
      });
      editFields.value = allCols.filter((c: any) => !c.isreadonly || ['projectcode', 'projectname', 'id'].includes((c.columnname||'').toLowerCase()))
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          ...c, columnname: camelName(c.columnname||''), chname: c.chname,
          isreadonly: c.isreadonly, isnotnull: c.isnotnull || c.isNotNull || false,
          defaultvalue: c.defaultvalue ?? c.defaultValue ?? c.DefaultValue ?? null
        }));
      // 如果是新建，应用 ACLN defaultValue
      if (!isEdit.value) {
        editFields.value.forEach((f: any) => {
          const key = f.columnname;
          if (f.defaultvalue != null && f.defaultvalue !== '' && (form[key] === undefined || form[key] === null || form[key] === '')) {
            form[key] = f.defaultvalue;
          }
        });
      }
    }
  } catch { editFields.value = []; }
}

function handleCreate() { isEdit.value = false; Object.assign(form, initForm()); dialogVisible.value = true; }
function handleEdit(row: ProjDto) { isEdit.value = true; editingId.value = row.id; Object.assign(form, toCamelKeys(row)); dialogVisible.value = true; }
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
    // 保存时应用 ACLN defaultValue（空字段自动填入默认值）
    editFields.value.forEach((f: any) => {
      if (f.defaultvalue != null && f.defaultvalue !== '') {
        const pk = f.columnname[0]?.toUpperCase() + f.columnname.slice(1);
        if (!form[f.columnname] && form[f.columnname] !== 0 && form[f.columnname] !== false) {
          form[f.columnname] = f.defaultvalue;
        }
      }
    });
    const payload = toPascalKeys({ ...form });
    // 项目编号自动生成
    if (!payload.ProjectCode) payload.ProjectCode = "PJ" + new Date().toISOString().replace(/[^0-9]/g,'').slice(0,14);
    if (!payload.State) payload.State = "PDM_STATE1";

    if (isEdit.value) {
      delete payload.Id;
      delete payload.ProjectCode;
      delete payload.Creator;
      delete payload.CreateDate;
      delete payload.FlowCode;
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

async function handleDelete(row: ProjDto) {
  await ElMessageBox.confirm(`确定删除项目 "${row.projectName}"?`, "删除确认", { type: "warning" });
  const res = await remove(row.id);
  if (res.code === 200) { ElMessage.success("删除成功"); fetchData(); } else ElMessage.error(res.message);
}

async function handleBatchDelete() {
  if (!selectedRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 个项目?`, "批量删除", { type: "warning" });
  let failCount = 0;
  for (const r of selectedRows.value) {
    const res = await remove(r.id);
    if (res.code !== 200) failCount++;
  }
  ElMessage.success(`删除成功${failCount>0?`，${failCount}条失败`:''}`);
  selectedRows.value = [];
  fetchData();
}

const showColSetting = ref(false);

onMounted(() => { loadTableConfig(); loadDic(); fetchData(); });
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
</style>
