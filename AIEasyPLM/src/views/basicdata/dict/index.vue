<template>
  <div class="dict-management">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="字典分类">
          <el-select v-model="filter.dicClass" clearable placeholder="全部分类" @change="handleSearch" style="width:200px">
            <el-option v-for="c in dicClasses" :key="c" :label="c" :value="c" />
          </el-select>
        </el-form-item>
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="代码/名称" clearable @keyup.enter="handleSearch" style="width:180px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">数据字典</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColumnSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="handleSelectionChange">
        <el-table-column type="selection" width="45" fixed="left" />
        <el-table-column type="index" label="#" width="50" fixed="left" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :min-width="col.colWidth||80" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnName==='isDefault'" :type="row.isDefault?'success':'info'" size="small">{{ row.isDefault?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isUse'" :type="row.isUse?'success':'danger'" size="small">{{ row.isUse?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isSystem'" :type="row.isSystem?'warning':'info'" size="small">{{ row.isSystem?'是':'否' }}</el-tag>
            <span v-else>{{ row[col.columnName] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="140" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleEdit(row)">编辑</el-button>
            <el-button link type="danger" size="small" @click="handleDelete(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div class="mt-4 flex justify-end">
        <el-pagination v-model:current-page="pagination.page" v-model:page-size="pagination.pageSize"
          :page-sizes="[10,20,50,100]" :total="pagination.total"
          layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>

    <!-- Edit - ACLN-driven -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑字典':'新增字典'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-switch v-if="f.fieldType==='bool'" v-model="form[f.columnname]" :disabled="f.isreadonly" />
            <el-input-number v-else-if="f.fieldType==='int'" v-model="form[f.columnname]" :min="0" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- Column Setting - switch-based (same as form setting) -->
    <el-dialog v-model="showColumnSetting" title="列设置 — 数据字典(ADIC)" width="600px" @open="loadColSettingData">
      <p class="mb-3">共 {{ colSettingData.length }} 条</p>
      <el-table :data="colSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="160" />
        <el-table-column prop="chname" label="中文名" width="130" />
        <el-table-column prop="isvisable" label="表单显示" width="100">
          <template #default="{ row }">
            <el-switch v-model="row.isvisable" @change="toggleColumnVisible(row)" size="small" />
          </template>
        </el-table-column>
      </el-table>
      <template #footer><el-button @click="showColumnSetting=false">关闭</el-button></template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "DataDict" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getTableConfig as getAdicTableConfig, getAdicList, getAdicClasses, createAdic, updateAdic, deleteAdic, type AdicDto } from "@/api/adic";

// Column config
const tableConfig = ref<any[]>([]);
const allColumns = computed(() => [...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex));
const visibleColumns = computed(() => allColumns.value.filter(c => c.isVisable));

async function loadTableConfig() {
  try {
    const res = await getAdicTableConfig();
    if (res.code === 200) tableConfig.value = res.data.columns;
  } catch { tableConfig.value = []; }
}

// Data
const loading = ref(false);
const tableData = ref<AdicDto[]>([]);
const selectedRows = ref<AdicDto[]>([]);
const dicClasses = ref<string[]>([]);
const filter = reactive({ dicClass: "", keyword: "" });
const PS_KEY = 'dict_pageSize'; const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });
function handleSelectionChange(rows: AdicDto[]) { selectedRows.value = rows; }
async function fetchData() {
  loading.value = true;
  try {
    const res = await getAdicList({ page: pagination.page, pageSize: pagination.pageSize, dicClass: filter.dicClass || undefined, keyword: filter.keyword || undefined });
    if (res.code === 200) { tableData.value = res.data.items; pagination.total = res.data.total; }
  } finally { loading.value = false; }
}
async function loadClasses() { const res = await getAdicClasses(); if (res.code === 200) dicClasses.value = res.data; }
function handleSearch() { pagination.page = 1; fetchData(); }
function handlePageChange() { fetchData(); }
function handleSizeChange() { pagination.page = 1; localStorage.setItem(PS_KEY, String(pagination.pageSize)); fetchData(); }
function handleReset() { filter.dicClass = ""; filter.keyword = ""; handleSearch(); }

// ACLN-driven Edit
const dialogVisible = ref(false); const isEdit = ref(false); const submitLoading = ref(false);
const formRef = ref<FormInstance>(); const editingCode = ref("");
const initForm = (): any => ({ dicCode: "", dicName: "", shortCode: "", enName: "", dicClass: "", dicClassName: "", linesNo: "", backColor: "", remark: "", remarks: "", isDefault: false, isUse: true, isSystem: false });
const form = reactive<any>(initForm());
const editFields = ref<any[]>([]);
const boolFields = new Set(['isDefault','isUse','isSystem','IsDefault','IsUse','IsSystem']);
const intFields = new Set(['displayindex','colwidth']);

function editRules(f: any) { return f.isNotNull ? [{ required: true, message: f.chname+'不能为空', trigger: 'blur' }] : []; }
async function loadEditFields() {
  const r = await getAdicTableConfig();
  if (r.code === 200) {
    editFields.value = (r.data.columns||[]).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({
      ...c, columnname: c.columnName, chname: c.chName, isreadonly: c.isReadonly, isNotNull: c.isNotNull || false,
      fieldType: boolFields.has(c.columnName) ? 'bool' : intFields.has(c.columnName) ? 'int' : 'text'
    }));
  }
}
function handleCreate() { isEdit.value = false; const f=initForm(); if(filter.dicClass)f.dicClass=filter.dicClass; Object.assign(form,f); dialogVisible.value = true; }
function handleEdit(row: AdicDto) { isEdit.value = true; editingCode.value = row.dicCode; Object.assign(form, row); dialogVisible.value = true; }
function resetForm() { formRef.value?.resetFields(); }
async function handleSubmit() {
  const valid = await formRef.value?.validate().catch(() => false);
  if (!valid) return; submitLoading.value = true;
  try {
    const res = isEdit.value ? await updateAdic(editingCode.value, { ...form }) : await createAdic({ ...form });
    if (res.code === 200) { ElMessage.success(isEdit.value ? "修改成功" : "新增成功"); dialogVisible.value = false; fetchData(); loadClasses(); }
    else ElMessage.error(res.message);
  } finally { submitLoading.value = false; }
}
async function handleDelete(row: AdicDto) {
  await ElMessageBox.confirm(`确定删除 "${row.dicName}"?`, "删除确认", { type: "warning" });
  await deleteAdic(row.dicCode); ElMessage.success("删除成功"); fetchData(); loadClasses();
}
async function handleBatchDelete() {
  if (!selectedRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 条?`, "批量删除", { type: "warning" });
  for (const r of selectedRows.value) await deleteAdic(r.dicCode);
  ElMessage.success("删除成功"); selectedRows.value = []; fetchData(); loadClasses();
}

// Column Setting (same as form setting)
const showColumnSetting = ref(false);
const colSettingData = ref<any[]>([]);
async function loadColSettingData() {
  const r = await http.get<any>("/api/ACLN?pageSize=500&tableName=ADIC");
  if (r.code === 200) colSettingData.value = r.data.items || [];
}
async function toggleColumnVisible(col: any) {
  await http.request("put", `/api/ACLN/${col.id}`, { data: col });
  loadTableConfig(); fetchData();
}

onMounted(() => { loadTableConfig(); loadClasses(); fetchData(); });
</script>

<style scoped>
.dict-management { padding: 16px; }
.mb-4{margin-bottom:16px}.mb-3{margin-bottom:12px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.py-1{padding-top:4px;padding-bottom:4px}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
