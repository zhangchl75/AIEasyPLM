<template>
  <div class="sys-param">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="参数分组">
          <el-select v-model="filter.groupName" clearable placeholder="全部分组" @change="handleSearch" style="width:200px">
            <el-option v-for="g in groupList" :key="g" :label="g" :value="g" />
          </el-select>
        </el-form-item>
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="键/值/名称" clearable @keyup.enter="handleSearch" style="width:180px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">系统参数</div>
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
            <el-tag v-if="col.columnName==='isRead'" :type="row.isRead?'success':'info'" size="small">{{ row.isRead?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isCheck'" :type="row.isCheck?'warning':'info'" size="small">{{ row.isCheck?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isVisible'" :type="row.isVisible?'success':'info'" size="small">{{ row.isVisible?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='fValue' && row.isCheck" :type="row.fValue==='1'?'success':'info'" size="small">{{ row.fValue==='1'?'是':'否' }}</el-tag>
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

    <!-- Edit dialog — ACLN-driven -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑参数':'新增参数'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <!-- fValue 字段：isCheck=1 时显示开关，否则文本 -->
            <el-switch v-if="f.columnname==='fValue' && form.isCheck" v-model="form.fValue"
              active-value="1" inactive-value="0" :disabled="f.isreadonly" />
            <el-switch v-else-if="f.fieldType==='bool'" v-model="form[f.columnname]" :disabled="f.isreadonly" />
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

    <!-- Column Setting (shared component) -->
    <ReColumnSetting v-model:visible="showColumnSetting" api-prefix="/api/ASYS" @changed="onColSettingChanged" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "SysParam" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { getTableConfig, getAsysList, getAsysGroups, createAsys, updateAsys, deleteAsys, type AsysDto } from "@/api/asys";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";
import { camelName } from "@/utils/camelCase";

// Normalize column config: convert PascalCase column names to camelCase to match .NET serialization
function normalizeColumn(c: any) {
  const rawName = c.columnName || c.columnname || c.ColumnName || "";
  return {
    columnName: camelName(rawName),  // "GroupName" → "groupName", matches backend camelCase
    chName: c.chName || c.chname || c.ChName || "",
    displayIndex: c.displayIndex ?? c.displayindex ?? c.DisplayIndex ?? 0,
    isVisable: c.isVisable ?? c.isvisable ?? c.IsVisable ?? true,
    colWidth: c.colWidth ?? c.colwidth ?? c.ColWidth ?? 120,
    isReadonly: c.isReadonly ?? c.isreadonly ?? c.IsReadonly ?? false,
    isNotNull: c.isNotNull ?? c.IsNotNull ?? false,
    isFix: c.isFix ?? c.isfix ?? false,
  };
}

// Column config
const tableConfig = ref<any[]>([]);
const allColumns = computed(() => [...tableConfig.value].sort((a,b) => a.displayIndex - b.displayIndex));
const visibleColumns = computed(() => allColumns.value.filter(c => c.isVisable));

async function loadTableConfig() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      const columns = res.data.columns || [];
      tableConfig.value = columns.map(normalizeColumn);
    }
  } catch { tableConfig.value = []; }
}

// Data
const loading = ref(false);
const tableData = ref<AsysDto[]>([]);
const selectedRows = ref<AsysDto[]>([]);
const groupList = ref<string[]>([]);
const filter = reactive({ groupName: "", keyword: "" });
const PS_KEY = 'sysparam_pageSize';
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });

function handleSelectionChange(rows: any[]) { selectedRows.value = rows; }

async function fetchData() {
  loading.value = true;
  try {
    const res = await getAsysList({ page: pagination.page, pageSize: pagination.pageSize, groupName: filter.groupName || undefined, keyword: filter.keyword || undefined });
    if (res.code === 200) { tableData.value = res.data.items; pagination.total = res.data.total; }
  } finally { loading.value = false; }
}

async function loadGroups() { const res = await getAsysGroups(); if (res.code === 200) groupList.value = res.data; }

function handleSearch() { pagination.page = 1; fetchData(); }
function handlePageChange() { fetchData(); }
function handleSizeChange() { pagination.page = 1; localStorage.setItem(PS_KEY, String(pagination.pageSize)); fetchData(); }
function handleReset() { filter.groupName = ""; filter.keyword = ""; handleSearch(); }

// ACLN-driven Edit
const dialogVisible = ref(false); const isEdit = ref(false); const submitLoading = ref(false);
const formRef = ref<FormInstance>(); const editingId = ref(0);
const initForm = (): any => ({ id: 0, linesNo: null, sortNo: null, cateCode: "", groupName: "", fKey: "", fKeyName: "", fValue: "", isRead: false, isCheck: false, fDesc: "", isVisible: true });
const form = reactive<any>(initForm());
const editFields = ref<any[]>([]);
const boolFields = new Set(['isRead','isCheck','isVisible','IsRead','IsCheck','IsVisible']);
const intFields = new Set(['linesNo','sortNo','id','ID','LinesNo','SortNo']);

function editRules(f: any) { return f.isNotNull ? [{ required: true, message: f.chname+'不能为空', trigger: 'blur' }] : []; }

async function loadEditFields() {
  const r = await getTableConfig();
  if (r.code === 200) {
    editFields.value = (r.data.columns||[])
      .filter((c:any) => {
        const name = camelName(c.columnName || c.columnname || c.ColumnName || "");
        return name !== 'id';
      })
      .sort((a:any,b:any) => ((a.displayIndex ?? a.displayindex ?? 0) - (b.displayIndex ?? b.displayindex ?? 0)))
      .map((c:any) => {
        const raw = c.columnName || c.columnname || c.ColumnName || "";
        const name = camelName(raw);
        return {
          ...c,
          columnname: name,
          chname: c.chName || c.chname || c.ChName || "",
          isreadonly: c.isReadonly ?? c.isreadonly ?? false,
          isNotNull: c.isNotNull ?? c.IsNotNull ?? false,
          fieldType: boolFields.has(raw) ? 'bool' : intFields.has(raw) ? 'int' : 'text'
        };
      });
  }
}

function handleCreate() { isEdit.value = false; const f=initForm(); if(filter.groupName)f.groupName=filter.groupName; Object.assign(form,f); dialogVisible.value = true; }
function handleEdit(row: AsysDto) { isEdit.value = true; editingId.value = row.id; Object.assign(form, row); dialogVisible.value = true; }
function resetForm() { formRef.value?.resetFields(); }

async function handleSubmit() {
  const valid = await formRef.value?.validate().catch(() => false);
  if (!valid) return; submitLoading.value = true;
  try {
    const res = isEdit.value ? await updateAsys(editingId.value, { ...form }) : await createAsys({ ...form });
    if (res.code === 200) { ElMessage.success(isEdit.value ? "修改成功" : "新增成功"); dialogVisible.value = false; fetchData(); loadGroups(); }
    else ElMessage.error(res.message);
  } finally { submitLoading.value = false; }
}

async function handleDelete(row: AsysDto) {
  await ElMessageBox.confirm(`确定删除 "${row.fKey||row.fKeyName||row.id}"?`, "删除确认", { type: "warning" });
  await deleteAsys(row.id); ElMessage.success("删除成功"); fetchData(); loadGroups();
}

async function handleBatchDelete() {
  if (!selectedRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 条?`, "批量删除", { type: "warning" });
  for (const r of selectedRows.value) await deleteAsys(r.id);
  ElMessage.success("删除成功"); selectedRows.value = []; fetchData(); loadGroups();
}

// Column Setting
const showColumnSetting = ref(false);
function onColSettingChanged() { loadTableConfig(); fetchData(); }

onMounted(() => { loadTableConfig(); loadGroups(); fetchData(); });
</script>

<style scoped>
.sys-param { padding: 16px; }
.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
