<template>
  <div class="user-management">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true" :model="searchForm">
        <el-form-item v-for="sf in searchFields" :key="sf.columnName" :label="sf.chName">
          <el-input v-model="searchForm[sf.columnName]" :placeholder="'输入'+sf.chName" clearable style="width:160px" @keyup.enter="handleSearch" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
          <el-button @click="showSearchSetting=true">设置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">用户列表</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增用户</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColumnSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="handleSelectionChange">
        <el-table-column type="selection" width="45" fixed="left" />
        <el-table-column type="index" label="#" width="50" fixed="left" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :width="col.colWidth" :min-width="col.colWidth||100" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnName==='isOnline'" :type="row.isOnline?'success':'info'" size="small">{{ row.isOnline?'在线':'离线' }}</el-tag>
            <el-tag v-else-if="col.columnName==='state'" :type="row.state==='1'?'success':'danger'" size="small">{{ row.state==='1'?'启用':'禁用' }}</el-tag>
            <span v-else-if="col.columnName.includes('Date')">{{ row[col.columnName] ? new Date(row[col.columnName]).toLocaleString('zh-CN') : '' }}</span>
            <img v-else-if="col.columnName==='signPicBase64'&&row[col.columnName]" :src="'data:image/png;base64,'+row[col.columnName]" style="height:32px" />
            <span v-else-if="col.columnName==='userGroup'">{{ dicMap[row.userGroup] || row.userGroup }}</span>
            <span v-else>{{ row[col.columnName] ?? row[col.columnName.charAt(0).toLowerCase()+col.columnName.slice(1)] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="180" fixed="right">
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑用户':'新增用户'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="formData" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-switch v-if="f.fieldType==='bool'" v-model="formData[f.columnname]" :disabled="f.isreadonly" />
            <el-input-number v-else-if="f.fieldType==='int'" v-model="formData[f.columnname]" :min="0" style="width:100%" :readonly="f.isreadonly" />
            <div v-else-if="f.columnname==='signPicBase64'" style="width:100%;display:flex;align-items:center;justify-content:space-between">
              <img v-if="formData[f.columnname]" :src="'data:image/png;base64,'+formData[f.columnname]" style="height:32px;border:1px solid #ddd" />
              <span v-else class="text-gray-400">未设置</span>
              <el-upload accept="image/*" :show-file-list="false" :before-upload="handleSignUpload">
                <el-button>选择图片</el-button>
              </el-upload>
            </div>
            <el-select v-else-if="f.columnname==='userGroup'" v-model="formData[f.columnname]" style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="(name,code) in dicMap" :key="code" :label="name" :value="code" />
            </el-select>
            <el-input v-else-if="f.columnname==='pwd'" v-model="formData[f.columnname]" type="password" show-password :placeholder="isEdit?'留空不修改':''" :readonly="f.isreadonly" />
            <el-input v-else v-model="formData[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- Search Setting -->
    <el-dialog v-model="showSearchSetting" title="搜索字段设置" width="500px" @open="loadSearchSetting">
      <p class="mb-3">共 {{ searchSettingData.length }} 条</p>
      <el-table :data="searchSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="150" />
        <el-table-column prop="chname" label="中文名" width="120" />
        <el-table-column prop="ruleDisplay" label="搜索" width="80">
          <template #default="{ row }"><el-switch v-model="row.ruleDisplay" @change="toggleSearchField(row)" size="small" /></template>
        </el-table-column>
      </el-table>
      <template #footer><el-button @click="showSearchSetting=false">关闭</el-button></template>
    </el-dialog>

    <!-- Column Setting -->
    <el-dialog v-model="showColumnSetting" title="列设置 — 用户管理(AUSR)" width="600px" @open="loadColSetting">
      <p class="mb-3">共 {{ colSettingData.length }} 条</p>
      <el-table :data="colSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="160" />
        <el-table-column prop="chname" label="中文名" width="130" />
        <el-table-column prop="isvisable" label="表单显示" width="100">
          <template #default="{ row }"><el-switch v-model="row.isvisable" @change="toggleColVisible(row)" size="small" /></template>
        </el-table-column>
      </el-table>
      <template #footer><el-button @click="showColumnSetting=false">关闭</el-button></template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "UserManagement" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getTableConfig, getAusrList, createAusr, updateAusr, deleteAusr, type ColumnConfig, type AusrDto, type CreateUpdateAusrDto } from "@/api/ausr";

// Column config
const tableConfig = ref<any[]>([]);
const allColumns = computed(() => [...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex));
const visibleColumns = computed(() => allColumns.value.filter(c => c.isVisable));

async function loadTableConfig() {
  try {
    const res = await getTableConfig();
    if (res.code === 200) tableConfig.value = res.data.columns;
  } catch { tableConfig.value = []; }
}

// Data
const loading = ref(false); const tableData = ref<AusrDto[]>([]); const selectedRows = ref<AusrDto[]>([]);
const searchForm = reactive<Record<string,string>>({ keyword:"" });
const PS_KEY='user_pageSize';const pagination = reactive({ page:1, pageSize:Number(localStorage.getItem(PS_KEY))||20, total:0 });
const searchFields = computed(()=>allColumns.value.filter(c=>c.ruleDisplay));

function handleSelectionChange(rows:AusrDto[]){selectedRows.value=rows;}
async function fetchData(){
  loading.value=true;
  try{
    const r=await getAusrList({page:pagination.page,pageSize:pagination.pageSize,keyword:searchForm.keyword||undefined});
    if(r.code===200){tableData.value=r.data.items;pagination.total=r.data.total;}
  }finally{loading.value=false;}
}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}
function handleReset(){Object.keys(searchForm).forEach(k=>searchForm[k]="");pagination.page=1;fetchData();}

// ACLN-driven Edit
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);
const formRef=ref<FormInstance>();const editingAccount=ref("");
const initFormData=():any=>({account:"",accountName:"",empNo:"",pwd:"",userGroup:"UserNorm",userType:"UserType_Normal",isSSO:"1",isOnline:false,state:"1",pcname:"",cardNo:""});
const formData=reactive<any>(initFormData());
const editFields=ref<any[]>([]);
const dicMap=ref<Record<string,string>>({});
const boolFields=new Set(['isOnline','isSSO']);
const intFields=new Set([]);

async function loadDicMap(){
  const r=await http.get<any>("/api/ADIC?pageSize=500&dicClass=用户组");
  if(r.code===200){const m:Record<string,string>={};r.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.value=m;}
}

function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const r=await getTableConfig();
  if(r.code===200){
    editFields.value=(r.data.columns||[]).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({
      ...c,columnname:c.columnName,chname:c.chName,isreadonly:c.isReadonly,isNotNull:c.isNotNull||false,
      fieldType:boolFields.has(c.columnName)?'bool':intFields.has(c.columnName)?'int':'text'
    }));
  }
}
function handleSignUpload(file: File) {
  const reader = new FileReader();
  reader.onload = (e) => { (formData as any).signPicBase64 = (e.target!.result as string).split(',')[1]; };
  reader.readAsDataURL(file);
  return false; // prevent auto upload
}
function handleCreate(){isEdit.value=false;Object.assign(formData,initFormData());dialogVisible.value=true;}
function handleEdit(row:AusrDto){isEdit.value=true;editingAccount.value=row.account;Object.assign(formData,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){
  const ok=await formRef.value?.validate().catch(()=>false);if(!ok)return;submitLoading.value=true;
  try{
    const p={...formData};if(isEdit.value&&!p.pwd)delete p.pwd;
    const r=isEdit.value?await updateAusr(editingAccount.value,p):await createAusr(p);
    if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}
    else ElMessage.error(r.message);
  }finally{submitLoading.value=false;}
}
async function handleDelete(row:AusrDto){
  await ElMessageBox.confirm(`确定删除用户 "${row.accountName}"?`,"删除确认",{type:"warning"});
  const r=await deleteAusr(row.account);
  if(r.code===200){ElMessage.success("删除成功");fetchData();}
}
async function handleBatchDelete(){
  if(!selectedRows.value.length)return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 个用户？`,"批量删除",{type:"warning"});
  for(const row of selectedRows.value)await deleteAusr(row.account);
  ElMessage.success("删除成功");selectedRows.value=[];fetchData();
}

// Column Setting (ACLN switch-based)
const showColumnSetting=ref(false);const colSettingData=ref<any[]>([]);
async function loadColSetting(){
  const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=AUSR");
  if(r.code===200)colSettingData.value=r.data.items||[];
}
async function toggleColVisible(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();fetchData();}

// Search Setting (ACLN switch-based for RuleDisplay)
const showSearchSetting=ref(false);const searchSettingData=ref<any[]>([]);
async function loadSearchSetting(){
  const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=AUSR");
  if(r.code===200)searchSettingData.value=r.data.items||[];
}
async function toggleSearchField(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}

onMounted(()=>{loadTableConfig();loadDicMap();fetchData();});
</script>

<style scoped>
.user-management{padding:16px}.mb-4{margin-bottom:16px}.mb-3{margin-bottom:12px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
.text-gray-400{color:#9ca3af}
</style>
