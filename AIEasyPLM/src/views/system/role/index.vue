<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="角色编码/名称" clearable @keyup.enter="handleSearch" style="width:220px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">角色管理</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增角色</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="s=>selectedRows=s" row-key="roleCode">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnname" :prop="col.columnname"
          :label="col.chname" :min-width="col.colwidth||100" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnname==='state'" :type="row.state==='1'?'success':'info'" size="small">{{ row.state==='1'?'启用':'停用' }}</el-tag>
            <el-tag v-else-if="col.columnname==='rType'" size="small">{{ rTypeMap[row.rType]||row.rType||'-' }}</el-tag>
            <span v-else-if="col.columnname==='roleGroup'">{{ roleGroupMap[row.roleGroup]||row.roleGroup||'-' }}</span>
            <span v-else-if="col.columnname==='creator'">{{ ausrMap[row.creator]||row.creator||'-' }}</span>
            <span v-else-if="isDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnname] ?? '' }}</span>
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
          :page-sizes="[20,50,100]" :total="pagination.total"
          layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>

    <!-- Edit Dialog -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑角色':'新增角色'" width="550px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-select v-if="f.columnname==='state'" v-model="form.state" style="width:100%" :disabled="f.isreadonly">
              <el-option label="启用" value="1" />
              <el-option label="停用" value="0" />
            </el-select>
            <el-select v-else-if="f.columnname==='rType'" v-model="form.rType" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicRType" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='roleGroup'" v-model="form.roleGroup" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicRoleGroup" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-date-picker v-else-if="isDateCol(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly || (isEdit && f.columnname==='roleCode')" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <ReColumnSetting v-model:visible="showColSetting" api-prefix="/api/AROL" @changed="loadTableConfig" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "RoleManagement" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";
import { getTableConfig, getList, create, update, remove, type ArolDto } from "@/api/arol";

const loading = ref(false);
const tableData = ref<ArolDto[]>([]);
const selectedRows = ref<ArolDto[]>([]);
const filter = reactive({ keyword: "" });
const PS_KEY = "arol_pageSize";
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });
const tableConfig = ref<any[]>([]);
const visibleColumns = computed(() => [...tableConfig.value].sort((a, b) => a.displayindex - b.displayindex).filter(c => c.isvisable));

// AUSR
const ausrMap = ref<Record<string,string>>({});
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";

async function loadAusr() {
  const r = await http.get<any>("/api/AUSR?pageSize=9999");
  if (r.code === 200) {
    const m: Record<string,string> = {};
    (r.data.items||[]).forEach((u: any) => m[u.account] = u.accountName || u.account);
    ausrMap.value = m;
  }
}

// 字典：角色类型 / 角色分组
const dicRType = ref<any[]>([]);
const dicRoleGroup = ref<any[]>([]);
const rTypeMap = computed(() => { const m: Record<string,string> = {}; dicRType.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const roleGroupMap = computed(() => { const m: Record<string,string> = {}; dicRoleGroup.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });

async function loadDic() {
  const [r1, r2] = await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=角色类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=角色分组"),
  ]);
  if (r1.code === 200) dicRType.value = r1.data.items || [];
  if (r2.code === 200) dicRoleGroup.value = r2.data.items || [];
}

const dateFields = new Set(["createDate", "CreateDate"]);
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
const formRef = ref<FormInstance>(); const editingRoleCode = ref("");
const editFields = ref<any[]>([]);
const initForm = (): any => ({ roleCode: "", roleName: "", roleDesc: "", roleGroup: "", state: "1", rType: "1", remark: "" });
const form = reactive<any>(initForm());

function editRules(f: any) { return f.isnotnull ? [{ required: true, message: f.chname + "不能为空", trigger: "blur" }] : []; }

async function loadEditFields() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      const allCols = (res.data.columns || []).filter((c: any) => {
        const cn = (c.columnname || '').toLowerCase();
        return cn !== 'creator' && cn !== 'createdate';
      });
      editFields.value = allCols.filter((c: any) => !c.isreadonly || ['rolecode', 'rolename'].includes((c.columnname||'').toLowerCase()))
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          ...c, columnname: camelName(c.columnname||''), chname: c.chname, isreadonly: c.isreadonly, isnotnull: c.isnotnull || c.isNotNull || false
        }));
    }
  } catch { editFields.value = []; }
}

function handleCreate() { isEdit.value = false; Object.assign(form, initForm()); dialogVisible.value = true; }
function handleEdit(row: ArolDto) { isEdit.value = true; editingRoleCode.value = row.roleCode; Object.assign(form, toCamelKeys(row)); dialogVisible.value = true; }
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
    const payload = toPascalKeys({ ...form });
    if (isEdit.value) {
      delete payload.RoleCode;
      delete payload.Creator;
      delete payload.CreateDate;
      const res = await update(editingRoleCode.value, payload);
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

async function handleDelete(row: ArolDto) {
  await ElMessageBox.confirm(`确定删除角色 "${row.roleName}"?`, "删除确认", { type: "warning" });
  const res = await remove(row.roleCode);
  if (res.code === 200) { ElMessage.success("删除成功"); fetchData(); } else ElMessage.error(res.message);
}

async function handleBatchDelete() {
  if (!selectedRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 个角色?`, "批量删除", { type: "warning" });
  let failCount = 0;
  for (const r of selectedRows.value) {
    const res = await remove(r.roleCode);
    if (res.code !== 200) failCount++;
  }
  ElMessage.success(`删除成功${failCount>0?`，${failCount}条失败`:''}`);
  selectedRows.value = [];
  fetchData();
}

const showColSetting = ref(false);

onMounted(() => { loadTableConfig(); loadAusr(); loadDic(); fetchData(); });
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
</style>
