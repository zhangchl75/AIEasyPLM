<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="目录编码/名称" clearable @keyup.enter="handleSearch" style="width:220px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">{{ pageTitle }}</div>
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
            <el-tag v-if="col.columnname==='isSystem'" :type="row.isSystem?'warning':'info'" size="small">{{ row.isSystem?'是':'否' }}</el-tag>
            <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
            <span v-else-if="isDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnname] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="200" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleEdit(row)">编辑</el-button>
            <el-button link type="success" size="small" @click="handleDetail(row)">详情</el-button>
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑目录':'新增目录'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-switch v-if="f.columnname==='isSystem'" v-model="form[f.columnname]" :disabled="f.isreadonly" />
            <el-select v-else-if="f.columnname==='owner'" v-model="form[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-input-number v-else-if="f.columnname==='pId'" v-model="form[f.columnname]" :min="0" style="width:100%" :readonly="f.isreadonly" />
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

    <ReColumnSetting v-model:visible="showColSetting" api-prefix="/api/PDDIR" @changed="loadTableConfig" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProductLibrary" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { useRouter, useRoute } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";
import { getTableConfig, getPddirList, createPddir, updatePddir, deletePddir, type PddirDto } from "@/api/pddir";

const props = defineProps<{ folderType?: string }>();
const router = useRouter();
const route = useRoute();
const pageTitle = computed(() => (route.meta.title as string) || "产品库");
const loading = ref(false);
const tableData = ref<PddirDto[]>([]);
const selectedRows = ref<PddirDto[]>([]);
const filter = reactive({ keyword: "" });
const PS_KEY = "pddir_pageSize";
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });
const tableConfig = ref<any[]>([]);
const visibleColumns = computed(() => [...tableConfig.value].sort((a, b) => a.displayindex - b.displayindex).filter(c => c.isvisable));

// AUSR 用户列表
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
    const res = await getPddirList({ page: pagination.page, pageSize: pagination.pageSize, keyword: filter.keyword || undefined, folderType: props.folderType || "PDM_FOLDERTYPE1" } as any);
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
const initForm = (): any => ({ dirCode: "", dirName: "", description: "", pId: null, folderType: props.folderType || "PDM_FOLDERTYPE1", owner: currentAccount, isSystem: false, remark: "" });
const form = reactive<any>(initForm());

function editRules(f: any) { return f.isnotnull ? [{ required: true, message: f.chname + "不能为空", trigger: "blur" }] : []; }
async function loadEditFields() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      // 编辑表单: 按 ACLN isvisable 控制显示/隐藏，owner 始终显示
      editFields.value = (res.data.columns || []).filter((c: any) => !c.isreadonly && (c.isvisable || (c.columnname||'').toLowerCase()==='owner')).sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0)).map((c: any) => ({
        ...c, columnname: camelName(c.columnname||''), chname: c.chname, isreadonly: c.isreadonly, isnotnull: c.isnotnull || c.isNotNull || false
      }));
    }
  } catch { editFields.value = []; }
}
// toCamelKeys 已统一使用 @/utils/camelCase（匹配 .NET 序列化规则）
function handleCreate() { isEdit.value = false; Object.assign(form, initForm()); dialogVisible.value = true; }
function handleEdit(row: PddirDto) { isEdit.value = true; editingId.value = row.id; Object.assign(form, toCamelKeys(row)); dialogVisible.value = true; }
function resetForm() { formRef.value?.resetFields(); }
function handleDetail(row: PddirDto) { router.push({ path: "/product/library-detail", query: { id: row.id, dirName: row.dirName } }); }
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
    const res = isEdit.value ? await updatePddir(editingId.value, payload) : await createPddir(payload);
    if (res.code === 200) { ElMessage.success(isEdit.value ? "修改成功" : "新增成功"); dialogVisible.value = false; fetchData(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { submitLoading.value = false; }
}
async function handleDelete(row: PddirDto) {
  await ElMessageBox.confirm(`确定删除 "${row.dirName}"?`, "删除确认", { type: "warning" });
  const res = await deletePddir(row.id);
  if (res.code === 200) { ElMessage.success("删除成功"); fetchData(); } else ElMessage.error(res.message);
}
async function handleBatchDelete() {
  if (!selectedRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 条?`, "批量删除", { type: "warning" });
  for (const r of selectedRows.value) await deletePddir(r.id);
  ElMessage.success("删除成功"); selectedRows.value = []; fetchData();
}

// Column setting
const showColSetting = ref(false);

onMounted(() => { loadTableConfig(); loadAusr(); fetchData(); });
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
