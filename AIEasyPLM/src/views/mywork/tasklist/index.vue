<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true" :model="searchForm">
        <el-form-item v-for="sf in searchFields" :key="sf.columnName" :label="sf.chName">
          <el-select v-if="sf.columnName==='taskClass'" v-model="searchForm[sf.columnName]" clearable :placeholder="'选择'+sf.chName" style="width:160px">
            <el-option v-for="(name,code) in dicMap.taskClass" :key="code" :label="name" :value="code" />
          </el-select>
          <el-select v-else-if="sf.columnName==='taskLevel'" v-model="searchForm[sf.columnName]" clearable :placeholder="'选择'+sf.chName" style="width:160px">
            <el-option v-for="(name,code) in dicMap.taskLevel" :key="code" :label="name" :value="code" />
          </el-select>
          <el-select v-else-if="sf.columnName==='state'" v-model="searchForm[sf.columnName]" clearable :placeholder="'选择'+sf.chName" style="width:160px">
            <el-option v-for="(name,code) in dicMap.state" :key="code" :label="name" :value="code" />
          </el-select>
          <el-select v-else-if="userSelectFields.includes(sf.columnName)" v-model="searchForm[sf.columnName]" clearable filterable :placeholder="'选择'+sf.chName" style="width:160px">
            <el-option v-for="u in userList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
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
        <div class="text-lg font-medium">任务列表</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button :disabled="selectedRows.length===0" @click="handleBatchSend">派送</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe highlight-current-row @current-change="r=>currentRow=r" @selection-change="s=>selectedRows=s" row-key="id">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :min-width="col.colWidth||100" show-overflow-tooltip>
          <template #default="{ row }">
            <span v-if="col.columnName==='taskClass'">{{ dicMap.taskClass[row.taskClass]||row.taskClass }}</span>
            <span v-else-if="col.columnName==='taskLevel'">{{ dicMap.taskLevel[row.taskLevel]||row.taskLevel }}</span>
            <el-tag v-else-if="col.columnName==='state'" size="small">{{ dicMap.state[row.state]||row.state }}</el-tag>
            <span v-else-if="col.columnName==='sender'">{{ userNameMap[row.sender]||row.sender }}</span>
            <span v-else-if="col.columnName==='receiver'">{{ userNameMap[row.receiver]||row.receiver }}</span>
            <span v-else-if="col.columnName==='toReporter'">{{ userNameMap[row.toReporter]||row.toReporter }}</span>
            <span v-else-if="col.columnName==='isComplete'">{{ row.isComplete?'已完成':'未完成' }}</span>
            <span v-else-if="col.columnName.includes('Date')&&row[col.columnName]">{{ row[col.columnName]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnName]??'' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="200" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleDetail(row)">任务详情</el-button>
            <el-button link type="success" size="small" @click="openAttDialog(row)">附件</el-button>
            <el-button v-if="!row.receivedDate" link type="success" size="small" @click="handleAccept(row)">接受</el-button>
            <el-button v-if="row.state==='PDM_TASKSTATE7'" link type="warning" size="small" @click="handleEdit(row)">编辑</el-button>
            <el-button v-if="row.state==='PDM_TASKSTATE7'" link type="danger" size="small" @click="handleDelete(row)">删除</el-button>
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑任务':'新增任务'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-date-picker v-if="colDateFields.has(f.columnname)" v-model="form[f.columnname]" type="date" value-format="YYYY-MM-DD" style="width:100%" :readonly="f.isreadonly" />
            <el-date-picker v-else-if="colDateTimeFields.has(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-select v-else-if="f.columnname==='taskClass'" v-model="form[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="(name,code) in dicMap.taskClass" :key="code" :label="name" :value="code" />
            </el-select>
            <el-select v-else-if="f.columnname==='taskLevel'" v-model="form[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="(name,code) in dicMap.taskLevel" :key="code" :label="name" :value="code" />
            </el-select>
            <el-select v-else-if="userSelectFields.includes(f.columnname)" v-model="form[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in userList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-select v-else-if="f.columnname==='state'" v-model="form[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="(name,code) in dicMap.state" :key="code" :label="name" :value="code" />
            </el-select>
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" />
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

    <!-- Attachment Dialog -->
    <el-dialog v-model="showAttDialog" title="任务附件" width="800px">
      <AttachmentPanel v-if="attTaskId" ath-class="PTASK" :object-id="attTaskId" />
      <template #footer><el-button @click="showAttDialog=false">关闭</el-button></template>
    </el-dialog>

    <!-- Column Setting -->
    <el-dialog v-model="showColSetting" title="列设置" width="600px" @open="loadColSetting">
      <el-table :data="colSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="160" />
        <el-table-column prop="chname" label="中文名" width="130" />
        <el-table-column prop="isvisable" label="显示" width="100">
          <template #default="{ row }"><el-switch v-model="row.isvisable" @change="toggleCol(row)" size="small" /></template>
        </el-table-column>
      </el-table>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "TaskList" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { useRouter } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import AttachmentPanel from "@/components/AttachmentPanel/index.vue";

const router = useRouter();
const loading=ref(false); const tableData=ref<any[]>([]); const selectedRows=ref<any[]>([]); const currentRow=ref<any>(null);
const searchForm=reactive<Record<string,string>>({});
const searchFields=computed(()=>allColumns.value.filter(c=>c.ruleDisplay));
const pagination=reactive({page:1,pageSize:50,total:0});
const tableConfig=ref<any[]>([]);
const allColumns=computed(()=>[...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex));
const visibleColumns=computed(()=>allColumns.value.filter(c=>c.isVisable));

const stateMap:Record<string,string>={
  'PDM_TASKSTATE1':'待接受','PDM_TASKSTATE2':'已接受','PDM_TASKSTATE3':'进行中',
  'PDM_TASKSTATE4':'已汇报','PDM_TASKSTATE5':'已完成','PDM_TASKSTATE7':'已关闭'
};

async function loadTableConfig(){
  const r=await http.get<any>("/api/PTASK/table-config");
  if(r.code===200) tableConfig.value=(r.data.columns||[]).map((c:any)=>({...c,columnName:c.columnName||c.columnname,chName:c.chName||c.chname,isVisable:c.isVisable??true,displayIndex:c.displayIndex??c.displayindex??0,colWidth:c.colWidth||100}));
}
async function fetchData(){
  loading.value=true;
  try{
    const activeFields=Object.entries(searchForm).filter(([,v])=>!!v);
    const keyword=activeFields.map(([,v])=>v).join(' ')||undefined;
    const r=await http.get<any>("/api/PTASK",{params:{page:pagination.page,pageSize:pagination.pageSize,keyword}});
    if(r.code===200){tableData.value=r.data.items||[];pagination.total=r.data.total;}
  }finally{loading.value=false;}
}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;fetchData();}
function handleReset(){Object.keys(searchForm).forEach(k=>searchForm[k]="");handleSearch();}
function handleDetail(row:any){router.push({path:"/mywork/taskdetail",query:{id:row.id}});}
async function handleAccept(row:any){
  if(row.receiver!==currentAccount){ElMessage.warning("只有接受人本人才能接受该任务");return;}
  const r=await http.request<any>("put",`/api/PTASK/${row.id}/accept`);
  if(r.code===200){ElMessage.success("已接受任务");fetchData();}
  else ElMessage.error(r.message||"操作失败");
}
async function handleDelete(row:any){
  await ElMessageBox.confirm(`确定删除任务 "${row.taskName||row.taskCode}"?`,"删除确认",{type:"warning"});
  const r=await http.request<any>("delete",`/api/PTASK/${row.id}`);
  if(r.code===200){ElMessage.success("删除成功");fetchData();}
  else ElMessage.error(r.message||"删除失败");
}
async function handleBatchDelete(){
  if(!selectedRows.value.length)return;
  await ElMessageBox.confirm(`确定删除 ${selectedRows.value.length} 个任务？`,"批量删除",{type:"warning"});
  for(const r of selectedRows.value){await http.request<any>("delete",`/api/PTASK/${r.id}`);}
  ElMessage.success("删除成功");selectedRows.value=[];fetchData();
}
async function handleBatchSend(){
  if(!selectedRows.value.length)return;
  const unaccepted=selectedRows.value.filter(r=>r.receivedDate);
  if(unaccepted.length>0){ElMessage.warning("已接受的任务不能派送，请取消选择");return;}
  await ElMessageBox.confirm(`确定派送 ${selectedRows.value.length} 个任务？`,"派送确认",{type:"warning"});
  const today=new Date().toISOString().split('T')[0];
  for(const r of selectedRows.value){
    await http.request<any>("put",`/api/PTASK/${r.id}`,{data:{...r,senderDate:today}});
  }
  ElMessage.success("派送成功");selectedRows.value=[];fetchData();
}

// ACLN-driven Edit
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);
const formRef=ref<FormInstance>();const editingId=ref(0);
const currentAccount=storageLocal().getItem<any>("user-info")?.username??"";
const todayStr=()=>{const d=new Date();return d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')+'-'+String(d.getDate()).padStart(2,'0');};
const genTaskCode=()=>{const d=new Date();return 'T'+d.getFullYear()+String(d.getMonth()+1).padStart(2,'0')+String(d.getDate()).padStart(2,'0')+String(d.getHours()).padStart(2,'0')+String(d.getMinutes()).padStart(2,'0')+String(d.getSeconds()).padStart(2,'0');};
const initForm=():any=>({taskClass:"",taskCode:genTaskCode(),taskName:"",taskDesc:"",taskLevel:"",productionCode:"",sender:currentAccount,processDesc:"",state:"PDM_TASKSTATE7",setStartDate:null,setCompleteDate:null,remark:"",creator:currentAccount,createDate:todayStr()});
const form=reactive<any>(initForm());
const colDateFields=new Set(['setStartDate','setCompleteDate']);
const colDateTimeFields=new Set(['senderDate','receivedDate','lastReportDate','createDate','realyCompleteDate']);
const editFields=ref<any[]>([]);
const dicMap=reactive<{taskClass:Record<string,string>,taskLevel:Record<string,string>,state:Record<string,string>}>({taskClass:{},taskLevel:{},state:{}});
const userList=ref<any[]>([]);
const userNameMap=ref<Record<string,string>>({});
const userSelectFields=['sender','receiver','toReporter'];
async function loadUserList(){
  const r=await http.get<any>("/api/AUSR?pageSize=9999");
  if(r.code===200){userList.value=r.data.items||[];const m:Record<string,string>={};userList.value.forEach((u:any)=>{m[u.account]=u.accountName||u.account});userNameMap.value=m;}
}

function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const [cfgR,clsR,lvR,stR]=await Promise.all([
    http.get<any>("/api/PTASK/table-config"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=任务类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=任务状态")
  ]);
  if(cfgR.code===200) editFields.value=(cfgR.data.columns||[]).filter((c:any)=>c.isVisable).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({...c,columnname:c.columnName,chname:c.chName,isreadonly:c.isReadonly,isNotNull:c.isNotNull||false}));
  if(clsR.code===200){const m:Record<string,string>={};clsR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.taskClass=m;}
  if(lvR.code===200){const m:Record<string,string>={};lvR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.taskLevel=m;}
  if(stR.code===200){const m:Record<string,string>={};stR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.state=m;}
}
function handleCreate(){isEdit.value=false;Object.assign(form,initForm());dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingId.value=row.id;Object.assign(form,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){
  const ok=await formRef.value?.validate().catch(()=>false);if(!ok)return;
  submitLoading.value=true;
  try{
    const r=isEdit.value?await http.request<any>("put",`/api/PTASK/${editingId.value}`,{data:{...form}}):await http.request<any>("post","/api/PTASK",{data:{...form}});
    if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}
    else ElMessage.error(r.message||"保存失败");
  }catch(e:any){ElMessage.error(e?.message||"请求异常");}
  finally{submitLoading.value=false;}
}

const showColSetting=ref(false);const colSettingData=ref<any[]>([]);
async function loadColSetting(){
  const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=PTASK");
  if(r.code===200) colSettingData.value=r.data.items||[];
}
async function toggleCol(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}
const showSearchSetting=ref(false);const searchSettingData=ref<any[]>([]);
	const showAttDialog=ref(false);const attTaskId=ref(0);
	function openAttDialog(row:any){attTaskId.value=row.id;showAttDialog.value=true;}
async function loadSearchSetting(){
  const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=PTASK");
  if(r.code===200) searchSettingData.value=(r.data.items||[]).sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0));
}
async function toggleSearchField(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}
async function loadDictionaries(){
  const [clsR,lvR,stR]=await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=任务类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=任务状态")
  ]);
  if(clsR.code===200){const m:Record<string,string>={};clsR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.taskClass=m;}
  if(lvR.code===200){const m:Record<string,string>={};lvR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.taskLevel=m;}
  if(stR.code===200){const m:Record<string,string>={};stR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.state=m;}
}
onMounted(()=>{loadTableConfig();loadDictionaries();loadUserList();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
