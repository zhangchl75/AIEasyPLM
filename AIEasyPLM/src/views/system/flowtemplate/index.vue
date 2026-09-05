<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="流程编码/名称" clearable @keyup.enter="handleSearch" style="width:220px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">流程模板</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增模板</el-button>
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
            <el-tag v-if="col.columnname==='templeteState'" :type="row.templeteState==='PDM_STATE1'?'info':'success'" size="small">
              {{ row.templeteState==='PDM_STATE1'?'编辑中':'已发布' }}
            </el-tag>
            <span v-else-if="col.columnname==='flowClass'">{{ dicFlowClassMap[row.flowClass]||row.flowClass||'-' }}</span>
            <span v-else-if="col.columnname==='flowForm'">{{ dicFlowFormMap[row.flowForm]||row.flowForm||'-' }}</span>
            <el-tag v-else-if="col.columnname==='isPublic'" :type="row.isPublic?'success':'info'" size="small">
              {{ row.isPublic?'是':'否' }}
            </el-tag>
            <span v-else-if="col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
            <span v-else-if="isDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnname] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="330" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleDesign(row)">设计</el-button>
            <el-button link type="warning" size="small" @click="handleEdit(row)" :disabled="row.templeteState!=='PDM_STATE1'">编辑</el-button>
            <el-button v-if="row.templeteState==='PDM_STATE1'" link type="success" size="small" @click="handlePublish(row, true)">发布</el-button>
            <el-button v-else link type="info" size="small" @click="handlePublish(row, false)">取消发布</el-button>
            <el-button link type="danger" size="small" @click="handleDelete(row)" :disabled="row.templeteState!=='PDM_STATE1'">删除</el-button>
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑流程模板':'新增流程模板'" width="600px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-switch v-if="f.columnname==='isPublic'||f.columnname==='isTemplete'" v-model="form[f.columnname]" :disabled="true" />
            <el-select v-else-if="f.columnname==='flowClass'" v-model="form.flowClass" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicFlowClass" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='flowForm'" v-model="form.flowForm" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicFlowForm" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-date-picker v-else-if="isDateCol(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <ReColumnSetting v-model:visible="showColSetting" api-prefix="/api/AFLOW" @changed="loadTableConfig" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "FlowTemplate" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { useRouter } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";
import { getTableConfig, getList, create, update, remove, publish, type AflowDto } from "@/api/aflow";

const router = useRouter();
const loading = ref(false);
const tableData = ref<AflowDto[]>([]);
const selectedRows = ref<AflowDto[]>([]);
const filter = reactive({ keyword: "" });
const PS_KEY = "aflow_pageSize";
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });
const tableConfig = ref<any[]>([]);
const visibleColumns = computed(() => [...tableConfig.value].sort((a, b) => a.displayindex - b.displayindex).filter(c => c.isvisable));

const ausrList = ref<any[]>([]);
const ausrMap = ref<Record<string,string>>({});
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";

async function loadAusr() {
  const r = await http.get<any>("/api/AUSR?pageSize=9999");
  if (r.code === 200) {
    ausrList.value = r.data.items || [];
    const m: Record<string,string> = {};
    ausrList.value.forEach((u: any) => m[u.account] = u.accountName || u.account);
    ausrMap.value = m;
  }
}

// ADIC 字典：流程模板分类 / 流程单据类型
const dicFlowClass = ref<any[]>([]);
const dicFlowForm = ref<any[]>([]);
const dicFlowClassMap = computed(() => { const m: Record<string,string> = {}; dicFlowClass.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const dicFlowFormMap = computed(() => { const m: Record<string,string> = {}; dicFlowForm.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });

async function loadDic() {
  const [r1, r2] = await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=流程模板分类"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=流程单据类型"),
  ]);
  if (r1.code === 200) dicFlowClass.value = r1.data.items || [];
  if (r2.code === 200) dicFlowForm.value = r2.data.items || [];
}

const dateFields = new Set(["createDate", "updateDate", "CreateDate", "UpdateDate"]);
function isDateCol(name: string) { return dateFields.has(name); }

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
    const res = await getList({ page: pagination.page, pageSize: pagination.pageSize, keyword: filter.keyword || undefined });
    if (res.code === 200) { tableData.value = (res.data.items||[]).map(toCamelKeys); pagination.total = res.data.total; }
  } finally { loading.value = false; }
}

function handleSearch() { pagination.page = 1; fetchData(); }
function handlePageChange() { fetchData(); }
function handleSizeChange() { pagination.page = 1; localStorage.setItem(PS_KEY, String(pagination.pageSize)); fetchData(); }
function handleReset() { filter.keyword = ""; handleSearch(); }

// Edit dialog
const dialogVisible = ref(false); const isEdit = ref(false); const submitLoading = ref(false);
const formRef = ref<FormInstance>(); const editingId = ref(0);
const editFields = ref<any[]>([]);
const initForm = (): any => {
  const now = new Date();
  const pad = (n: number) => String(n).padStart(2, '0');
  const code = 'F' + now.getFullYear() + pad(now.getMonth()+1) + pad(now.getDate()) + pad(now.getHours()) + pad(now.getMinutes()) + pad(now.getSeconds());
  return { flowCode: code, flowName: "", flowDesc: "", flowClass: "", flowForm: "", remark: "" };
};
const form = reactive<any>(initForm());

function editRules(f: any) { return f.isnotnull ? [{ required: true, message: f.chname + "不能为空", trigger: "blur" }] : []; }

async function loadEditFields() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      const allCols = (res.data.columns || []).filter((c: any) => {
        const cn = (c.columnname || '').toLowerCase();
        return cn !== 'id' && cn !== 'creator' && cn !== 'createdate' && cn !== 'updator' && cn !== 'updatedate';
      });
      editFields.value = allCols.filter((c: any) => !c.isreadonly || (c.columnname||'').toLowerCase()==='flowclass')
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          ...c, columnname: camelName(c.columnname||''), chname: c.chname, isreadonly: c.isreadonly, isnotnull: c.isnotnull || c.isNotNull || false
        }));
    }
  } catch { editFields.value = []; }
}

function handleCreate() { isEdit.value = false; Object.assign(form, initForm()); dialogVisible.value = true; }
function handleEdit(row: AflowDto) { isEdit.value = true; editingId.value = row.id; Object.assign(form, toCamelKeys(row)); dialogVisible.value = true; }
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
    // 编辑时只传可修改字段
    if (isEdit.value) {
      delete payload.Id;
      delete payload.FlowCode;
      delete payload.TempleteState;
      delete payload.IsPublic;
      delete payload.IsTemplete;
      delete payload.IsHaveObject;
      delete payload.FlowState;
      delete payload.ObjectClass;
      delete payload.ObjectId;
      delete payload.Creator;
      delete payload.CreateDate;
    }
    const res = isEdit.value ? await update(editingId.value, payload) : await create(payload);
    if (res.code === 200) { ElMessage.success(isEdit.value ? "修改成功" : "新增成功"); dialogVisible.value = false; fetchData(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { submitLoading.value = false; }
}

async function handleDelete(row: AflowDto) {
  await ElMessageBox.confirm(`确定删除流程模板 "${row.flowName}"?`, "删除确认", { type: "warning" });
  const res = await remove(row.id);
  if (res.code === 200) { ElMessage.success("删除成功"); fetchData(); } else ElMessage.error(res.message);
}

async function handleBatchDelete() {
  if (!selectedRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 条记录?`, "批量删除", { type: "warning" });
  let failCount = 0;
  for (const r of selectedRows.value) {
    const res = await remove(r.id);
    if (res.code !== 200) failCount++;
  }
  ElMessage.success(`删除成功${failCount>0?`，${failCount}条失败`:''}`);
  selectedRows.value = [];
  fetchData();
}

async function handlePublish(row: AflowDto, isPublic: boolean) {
  const action = isPublic ? "发布" : "取消发布";
  await ElMessageBox.confirm(`确定${action}流程模板 "${row.flowName}"?`, `${action}确认`, { type: "warning" });
  const res = await publish(row.id, isPublic);
  if (res.code === 200) { ElMessage.success(`${action}成功`); fetchData(); } else ElMessage.error(res.message);
}

function handleDesign(row: AflowDto) {
  router.push({ path: "/system/flowtemplate/design", query: { id: row.id, name: row.flowName } });
}

const showColSetting = ref(false);

onMounted(() => { loadTableConfig(); loadAusr(); loadDic(); fetchData(); });
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
</style>
