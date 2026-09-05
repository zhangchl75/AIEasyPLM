<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="表名">
          <el-select v-model="filter.tableName" clearable placeholder="全部" @change="handleSearch" style="width:160px">
            <el-option v-for="t in tableNames" :key="t" :label="t" :value="t" />
          </el-select>
        </el-form-item>
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="列名/中文名" clearable @keyup.enter="handleSearch" style="width:180px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">表单设置</div>
        <div class="flex gap-2">
          <el-button type="success" :disabled="!filter.tableName" @click="showImportDialog=true">导入字段</el-button>
          <el-button type="warning" :disabled="!filter.tableName" @click="handleCleanOrphans">清理字段</el-button>
          <el-button :disabled="!filter.tableName" @click="handleRenumber">重排序号</el-button>
          <el-button :disabled="!filter.tableName" @click="showColSetting=true">列设置</el-button>
          <el-button type="primary" :disabled="!filter.tableName" @click="handleCreate">新增配置</el-button>
        </div>
      </div>
      <!-- ACLN-driven dynamic table -->
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="handleSelectionChange">
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :width="col.colWidth" :min-width="col.colWidth||80" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnName==='isvisable'" :type="row.isvisable?'success':'info'" size="small">
              {{ row.isvisable?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='ruleDisplay'" :type="row.ruleDisplay?'success':'info'" size="small">
              {{ row.ruleDisplay?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isfix'" :type="row.isfix?'warning':'info'" size="small">
              {{ row.isfix?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isreadonly'" :type="row.isreadonly?'danger':'info'" size="small">
              {{ row.isreadonly?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isNeed'" :type="row.isNeed?'warning':'info'" size="small">
              {{ row.isNeed?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isNotNull'" :type="row.isNotNull?'warning':'info'" size="small">
              {{ row.isNotNull?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isKey'" :type="row.isKey?'':'info'" size="small">
              {{ row.isKey?'是':'否' }}</el-tag>
            <span v-else>{{ row[col.columnName] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="230" fixed="right">
          <template #default="{ row }">
            <el-button link type="info" size="small" :disabled="!canMoveUp(row)" @click="handleMove(row,'up')">上移</el-button>
            <el-button link type="info" size="small" :disabled="!canMoveDown(row)" @click="handleMove(row,'down')">下移</el-button>
            <el-button link type="primary" size="small" @click="handleEdit(row)">编辑</el-button>
            <el-button v-if="!row.isNeed" link type="danger" size="small" @click="handleDelete(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div class="mt-4 flex justify-end">
        <el-pagination v-model:current-page="pagination.page" v-model:page-size="pagination.pageSize"
          :page-sizes="[10,20,50,100]" :total="pagination.total"
          layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>

    <!-- Column Setting -->
    <el-dialog v-model="showColSetting" title="列设置" width="600px" @open="loadColSettingData">
      <p class="mb-3">表名: <b>{{ colSettingTable || '未选择' }}</b>，共 {{ colSettingData.length }} 条</p>
      <el-table :data="colSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="150" />
        <el-table-column prop="chname" label="中文名" width="130" />
        <el-table-column prop="isvisable" label="表单显示" width="100">
          <template #default="{ row }">
            <el-switch v-model="row.isvisable" @change="toggleVisible(row)" size="small" />
          </template>
        </el-table-column>
      </el-table>
      <template #footer><el-button @click="showColSetting=false">关闭</el-button></template>
    </el-dialog>

    <!-- Import -->
    <el-dialog v-model="showImportDialog" title="从数据库导入字段" width="600px" @open="importTableName=filter.tableName||'';importColumns=[];importSelected=[]">
      <el-form :inline="true">
        <el-form-item label="表名"><el-input v-model="importTableName" placeholder="如 AUSR" style="width:200px" @keyup.enter="handleImportPreview" /></el-form-item>
        <el-form-item><el-button type="primary" :loading="importLoading" @click="handleImportPreview">预览字段</el-button></el-form-item>
      </el-form>
      <el-table v-if="importColumns.length>0" :data="importColumns" border max-height="400" @selection-change="handleImportSelection">
        <el-table-column type="selection" width="45" />
        <el-table-column prop="columnname" label="列名" width="160" />
        <el-table-column prop="chname" label="中文名" width="120" />
      </el-table>
      <template #footer>
        <el-button @click="showImportDialog=false">取消</el-button>
        <el-button type="primary" :disabled="importSelected.length===0" :loading="importSaving" @click="handleImportSave">导入选中 ({{ importSelected.length }})</el-button>
      </template>
    </el-dialog>

    <!-- Edit - ACLN-driven form fields, 2-column layout -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑配置':'新增配置'" width="800px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFieldConfigs" :key="f.columnname">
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
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "FormSetting" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getAclnList, getAclnTables, createAcln, updateAcln, deleteAcln, type AclnDto } from "@/api/acln";

const loading = ref(false);
const rawData = ref<AclnDto[]>([]);
const tableData = computed(() => [...rawData.value].sort((a,b) => (a.displayindex??0) - (b.displayindex??0)));
const selectedRows = ref<AclnDto[]>([]);
const tableNames = ref<string[]>([]);
const filter = reactive({ tableName: "", keyword: "" });
const PS_KEY = 'formsetting_pageSize';
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 50, total: 0 });

// ACLN-driven columns: use ACLN list for tablename='ACLN', isvisable=1, ordered by displayindex
const selfColumns = ref<AclnDto[]>([]);
const allColumns = computed(() => [...selfColumns.value]
  .filter(c => c.isvisable)
  .sort((a,b)=>(a.displayindex||0)-(b.displayindex||0))
  .map(c => ({ columnName: c.columnname, chName: c.chname, displayIndex: c.displayindex, isVisable: c.isvisable, colWidth: c.colwidth, isFix: c.isfix }))
);
const visibleColumns = computed(() => allColumns.value);
async function loadSelfConfig() {
  try {
    const res = await getAclnList({ pageSize: 200, tableName: "ACLN" });
    if (res.code === 200) selfColumns.value = res.data.items;
  } catch { selfColumns.value = []; }
}

function canMoveUp(row: AclnDto) {
  const visible = tableData.value.filter(r => r.isvisable && r.tablename === row.tablename).sort((a,b)=>(a.displayindex||0)-(b.displayindex||0));
  return visible.length>0 && visible[0].id !== row.id;
}
function canMoveDown(row: AclnDto) {
  const visible = tableData.value.filter(r => r.isvisable && r.tablename === row.tablename).sort((a,b)=>(a.displayindex||0)-(b.displayindex||0));
  return visible.length>0 && visible[visible.length-1].id !== row.id;
}

const dialogVisible = ref(false); const isEdit = ref(false); const submitLoading = ref(false);
const formRef = ref<FormInstance>(); const editingId = ref("");
const initForm = (): AclnDto => ({
  id:"",tablename:"",columnname:"",chname:"",enname:"",displayindex:0,colwidth:120,
  isvisable:true,isfix:false,isreadonly:false,ruleDisplay:false,ruleNo:0,
  isNeed:false,isNotNull:false,isKey:false,defaultValue:"",defaultSort:"",remark:""
});
const form = reactive<AclnDto>(initForm());

function handleSelectionChange(rows: AclnDto[]) { selectedRows.value = rows; }

async function fetchData() {
  loading.value = true;
  try {
    const r = await getAclnList({page:pagination.page,pageSize:pagination.pageSize,tableName:filter.tableName||undefined,keyword:filter.keyword||undefined});
    if(r.code===200){rawData.value=r.data.items;pagination.total=r.data.total;}
  }finally{loading.value=false;}
}
async function loadTables(){const r=await getAclnTables();if(r.code===200)tableNames.value=r.data;}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}
function handleReset(){filter.tableName="";filter.keyword="";handleSearch();}
// ACLN-driven edit fields
const editFieldConfigs = ref<any[]>([]);
const boolFields = new Set(['isvisable','isfix','isreadonly','isNeed','isNotNull','isKey','ruleDisplay','resultDisplay','isPrice','IsDefault','IsUse','IsSystem']);
const intFields = new Set(['displayindex','colwidth','ruleNo','resultNo','sortNo']);
function editRules(f: any) {
  const r: any[] = [];
  if (f.isNotNull) r.push({ required: true, message: f.chname+'不能为空', trigger: 'blur' });
  return r;
}
async function loadEditFields() {
  // Always load ACLN self-config (describes the ACLN table itself)
  const r = await getAclnList({ pageSize: 200, tableName: 'ACLN' });
  if (r.code === 200) {
    editFieldConfigs.value = (r.data.items || []).sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0)).map((c:any)=>({
      ...c,
      fieldType: boolFields.has(c.columnname) ? 'bool' : intFields.has(c.columnname) ? 'int' : 'text'
    }));
  }
}

function handleCreate(){isEdit.value=false;Object.assign(form,initForm());dialogVisible.value=true;}
function handleEdit(row:AclnDto){isEdit.value=true;editingId.value=row.id;Object.assign(form,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}

async function handleSubmit(){
  const ok=await formRef.value?.validate().catch(()=>false);
  if(!ok)return;submitLoading.value=true;
  try{
    const r=isEdit.value?await updateAcln(editingId.value,{...form}):await createAcln({...form});
    if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();loadTables();loadSelfConfig();}
    else ElMessage.error(r.message);
  }finally{submitLoading.value=false;}
}
async function handleDelete(row:AclnDto){
  if(row.isNeed){ElMessage.warning("必填字段(IsNeed=1)不允许删除");return;}
  await ElMessageBox.confirm(`确定删除 "${row.chname || row.columnname}"?`,"删除确认",{type:"warning"});
  const r=await deleteAcln(row.id);
  if(r.code===200){ElMessage.success("删除成功");fetchData();loadTables();loadSelfConfig();}
  else ElMessage.error(r.message);
}
async function handleMove(row:AclnDto,dir:string){
  const r:any=await http.request("post","/api/ACLN/reorder",{data:{id:row.id,direction:dir}});
  if(r.code===200)fetchData();else ElMessage.error(r.message);
}

// Column Setting
const showColSetting=ref(false);const colSettingData=ref<AclnDto[]>([]);
const colSettingTable = computed(() => filter.tableName);
async function loadColSettingData(){
  const t = colSettingTable.value;
  if(!t){colSettingData.value=[];return;}
  const r=await getAclnList({pageSize:500});
  if(r.code===200){
    colSettingData.value = (r.data.items||[]).filter((i:any)=>i.tablename===t);
  }
}
async function toggleVisible(col:AclnDto){await updateAcln(col.id,col);fetchData();loadSelfConfig();}

// Import
const showImportDialog=ref(false);const importTableName=ref("");const importLoading=ref(false);
const importSaving=ref(false);const importColumns=ref<AclnDto[]>([]);const importSelected=ref<AclnDto[]>([]);
function handleImportSelection(rows:AclnDto[]){importSelected.value=rows;}
async function handleImportPreview(){
  if(!importTableName.value)return;importLoading.value=true;importColumns.value=[];
  try{
    const r=await http.get<any>("/api/ACLN/import-columns",{params:{tableName:importTableName.value}});
    if(r.code===200){importColumns.value=r.data;if(r.data.length===0)ElMessage.info('所有字段已存在于ACLN表中');}
    else ElMessage.error(r.message);
  }finally{importLoading.value=false;}
}
async function handleImportSave(){
  importSaving.value=true;let ok=0;
  for(const col of importSelected.value){try{const r=await createAcln(col);if(r.code===200)ok++;}catch{}}
  ElMessage.success(`导入 ${ok}/${importSelected.value.length} 条`);
  importSaving.value=false;showImportDialog.value=false;importColumns.value=[];importTableName.value="";fetchData();loadTables();loadSelfConfig();
}
async function handleRenumber(){
  const tb=filter.tableName||await ElMessageBox.prompt('输入表名','重排序号').then(r=>r.value).catch(()=>null);
  if(!tb)return;
  const r:any=await http.request("post","/api/ACLN/renumber",{data:{id:tb,direction:""}});
  if(r.code===200){ElMessage.success(`已重排 ${r.data.updated} 条`);fetchData();}
  else ElMessage.error(r.message);
}
async function handleCleanOrphans(){
  const tb=filter.tableName||await ElMessageBox.prompt('输入表名','清理字段').then(r=>r.value).catch(()=>null);
  if(!tb)return;
  await ElMessageBox.confirm(`删除 ACLN 表 "${tb}" 中不存在的字段？`,"清理确认",{type:"warning"});
  const r:any=await http.request("delete","/api/ACLN/clean-orphans",{params:{tableName:tb}});
  if(r.code===200){ElMessage.success(`删除 ${r.data.deleted} 条`);fetchData();loadTables();loadSelfConfig();}
  else ElMessage.error(r.message);
}
onMounted(()=>{loadTables();loadSelfConfig();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}
.justify-end{justify-content:flex-end}.items-center{align-items:center}
.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
