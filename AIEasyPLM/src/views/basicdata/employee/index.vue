<template>
  <div class="page-container">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true" :model="searchForm">
        <el-form-item v-for="sf in searchFields" :key="sf.columnName" :label="sf.chName">
          <el-select v-if="sf.columnName==='depNo'" v-model="searchForm[sf.columnName]" clearable :placeholder="'选择'+sf.chName" style="width:160px">
            <el-option v-for="d in deptList" :key="d.depNo" :label="d.depNo+' '+d.depName" :value="d.depNo" />
          </el-select>
          <el-input v-else v-model="searchForm[sf.columnName]" :placeholder="'输入'+sf.chName" clearable style="width:160px" @keyup.enter="handleSearch" />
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
        <div class="text-lg font-medium">员工列表</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增员工</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColumnSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="handleSelectionChange">
        <el-table-column type="selection" width="45" fixed="left" />
        <el-table-column type="index" label="#" width="50" fixed="left" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :min-width="col.colWidth||100" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnName==='state'" :type="row.state==='1'?'success':'info'" size="small">{{ row.state==='1'?'已审批':'待审批' }}</el-tag>
            <span v-else-if="col.columnName==='sex'">{{ {0:'男',1:'女',2:'第三'}[row.sex]??'' }}</span>
            <span v-else-if="col.columnName==='isMarried'">{{ {0:'未婚',1:'已婚'}[row.isMarried]??'' }}</span>
            <span v-else-if="col.columnName==='depNo'">{{ deptNameMap[row.depNo]??row.depNo }}</span>
            <span v-else-if="col.columnName==='duteCode'">{{ dicMap.duty[row.duteCode]??row.duteCode }}</span>
            <span v-else-if="col.columnName==='specialty'">{{ dicMap.specialty[row.specialty]??row.specialty }}</span>
            <span v-else-if="col.columnName==='creator'">{{ userNameMap[row.creator]??row.creator }}</span>
            <span v-else-if="col.columnName.includes('Date')&&row[col.columnName]">{{ row[col.columnName]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnName]??'' }}</span>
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑员工':'新增员工'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="formData" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <template v-if="colDateFields.has(f.columnname)">
              <el-date-picker v-model="formData[f.columnname]" type="date" value-format="YYYY-MM-DD" style="width:100%" :readonly="f.isreadonly" />
            </template>
            <el-select v-else-if="f.columnname==='depNo'" v-model="formData[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in deptList" :key="d.depNo" :label="d.depNo+' '+d.depName" :value="d.depNo" />
            </el-select>
            <el-select v-else-if="f.columnname==='duteCode'" v-model="formData[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="(name,code) in dicMap.duty" :key="code" :label="name" :value="code" />
            </el-select>
            <el-select v-else-if="f.columnname==='sex'" v-model="formData[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option label="男" value="0" />
              <el-option label="女" value="1" />
              <el-option label="第三" value="2" />
            </el-select>
            <el-select v-else-if="f.columnname==='isMarried'" v-model="formData[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option label="未婚" value="0" />
              <el-option label="已婚" value="1" />
            </el-select>
            <el-select v-else-if="f.columnname==='specialty'" v-model="formData[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="(name,code) in dicMap.specialty" :key="code" :label="name" :value="code" />
            </el-select>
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
    <el-dialog v-model="showColumnSetting" title="列设置 — 员工管理(HEMP)" width="600px" @open="loadColSetting">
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
defineOptions({ name: "DataEmployee" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { getHempList, createHemp, updateHemp, deleteHemp } from "@/api/hemp";

// Column config
const tableConfig = ref<any[]>([]);
const allColumns = computed(() => [...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex));
const visibleColumns = computed(() => allColumns.value.filter(c => c.isVisable));
const searchFields = computed(()=>allColumns.value.filter(c=>c.ruleDisplay));
const colDateFields = new Set(['dateOfBirth','workDate','inDate','outDate','retireDate','createDate']);

async function loadTableConfig() {
  try {
    const res = await http.get<any>("/api/HEMP/table-config");
    if (res.code === 200) tableConfig.value = res.data.columns;
  } catch { tableConfig.value = []; }
}

// Data
const loading = ref(false); const tableData = ref<any[]>([]); const selectedRows = ref<any[]>([]);
const searchForm = reactive<Record<string,string>>({ empNo:"",empName:"",depNo:"",jobsKind:"" });
const PS_KEY='hemp_pageSize';const pagination = reactive({ page:1, pageSize:Number(localStorage.getItem(PS_KEY))||20, total:0 });

function handleSelectionChange(rows:any[]){selectedRows.value=rows;}
async function fetchData(){
  loading.value=true;
  try{
    // Build keyword from all search fields
    const activeFields = Object.entries(searchForm).filter(([k,v])=>!!v&&k!=='depNo');
    const keyword = activeFields.map(([,v])=>v).join(' ')||undefined;
    const r = await getHempList({page:pagination.page,pageSize:pagination.pageSize,keyword,depNo:searchForm.depNo||undefined});
    if(r.code===200){tableData.value=r.data.items;pagination.total=r.data.total;}
  }finally{loading.value=false;}
}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}
function handleReset(){Object.keys(searchForm).forEach(k=>searchForm[k]="");pagination.page=1;fetchData();}

// Dictionaries
const dicMap = reactive<{duty:Record<string,string>,specialty:Record<string,string>}>({duty:{},specialty:{}});
async function loadDicMap(){
  const [dutyR,specR]=await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=职务岗位"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=学历文凭")
  ]);
  if(dutyR.code===200){const m:Record<string,string>={};dutyR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.duty=m;}
  if(specR.code===200){const m:Record<string,string>={};specR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.specialty=m;}
}

// ACLN-driven Edit
  // Department list from HDEP
  const deptList=ref<any[]>([]);
  const deptNameMap=computed(()=>{const m:Record<string,string>={};deptList.value.forEach(d=>m[d.depNo]=d.depName);return m;});
  async function loadDeptList(){
    const r=await http.get<any>("/api/HDEP?pageSize=999");
    if(r.code===200) deptList.value=r.data.items||[];
  }
  // Account -> Chinese name mapping
  const userNameMap=ref<Record<string,string>>({});
  async function loadUserNameMap(){
    const r=await http.get<any>("/api/AUSR?pageSize=9999");
    if(r.code===200){(r.data.items||[]).forEach((u:any)=>userNameMap.value[u.account]=u.accountName||u.account);}
  }
  const currentAccountName=storageLocal().getItem<any>("user-info")?.nickname??"";
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);
const formRef=ref<FormInstance>();const editingEmpNo=ref("");
const initFormData=():any=>({empNo:"",empName:"",enName:"",sex:"",depNo:"",leader:"",birthOfPlace:"",dateOfBirth:null,originPlace:"",isMarried:"",houseType:"",houseHold:"",nationCode:"",faithCode:"",postCode:"",postLevel:"",duteCode:"",soSeNo:"",health:"",recruit:"",bankCode:"",bankAccount:"",specialty:"",state:"",workDate:null,inDate:null,outDate:null,retireDate:null,createDate:null,creator:currentAccountName,idCard:"",jobsKind:"",remark:""});
const formData=reactive<any>(initFormData());
const editFields=ref<any[]>([]);
const boolFields=new Set([]);

function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const r=await http.get<any>("/api/HEMP/table-config");
  if(r.code===200){
    editFields.value=(r.data.columns||[]).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({
      ...c,columnname:c.columnName,chname:c.chName,isreadonly:c.isReadonly,isNotNull:c.isNotNull||false,
      fieldType:boolFields.has(c.columnName)?'bool':'text'
    }));
  }
}
function handleCreate(){isEdit.value=false;Object.assign(formData,initFormData());dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingEmpNo.value=row.empNo;Object.assign(formData,row);if(row.creator)formData.creator=userNameMap.value[row.creator]||row.creator;dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){
  const ok=await formRef.value?.validate().catch(()=>false);if(!ok)return;submitLoading.value=true;
  try{
    const r=isEdit.value?await updateHemp(editingEmpNo.value,{...formData}):await createHemp({...formData});
    if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}
    else ElMessage.error(r.message);
  }finally{submitLoading.value=false;}
}
async function handleDelete(row:any){
  await ElMessageBox.confirm(`确定删除员工 "${row.empName}"?`,"删除确认",{type:"warning"});
  await deleteHemp(row.empNo);ElMessage.success("删除成功");fetchData();
}
async function handleBatchDelete(){
  if(!selectedRows.value.length)return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 个员工？`,"批量删除",{type:"warning"});
  for(const row of selectedRows.value)await deleteHemp(row.empNo);
  ElMessage.success("删除成功");selectedRows.value=[];fetchData();
}

// Column Setting (ACLN switch-based)
const showColumnSetting=ref(false);const colSettingData=ref<any[]>([]);
async function loadColSetting(){
  const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=HEMP");
  if(r.code===200)colSettingData.value=r.data.items||[];
}
async function toggleColVisible(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();fetchData();}

// Search Setting (ACLN switch-based for RuleDisplay)
const showSearchSetting=ref(false);const searchSettingData=ref<any[]>([]);
async function loadSearchSetting(){
  const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=HEMP");
  if(r.code===200)searchSettingData.value=r.data.items||[];
}
async function toggleSearchField(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}

onMounted(()=>{loadTableConfig();loadDicMap();loadDeptList();loadUserNameMap();fetchData();});
</script>

<style scoped>
.page-container{padding:16px}.mb-4{margin-bottom:16px}.mb-3{margin-bottom:12px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
