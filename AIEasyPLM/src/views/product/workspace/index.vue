<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="工作名称/对象类别" clearable @keyup.enter="handleSearch" style="width:200px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>
    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">工作区</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showWorkSetting=true">工作区设置</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="s=>selectedRows=s" row-key="id">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :min-width="col.colWidth||100" show-overflow-tooltip>
          <template #default="{row}">
            <span v-if="col.columnName.includes('Date')&&row[col.columnName]">{{ row[col.columnName]?.split('T')[0] }}</span>
            <span v-else-if="col.columnName==='documentClass'">{{ ddclNameMap[row.documentClass]||row.documentClass }}</span>
            <span v-else-if="col.columnName==='partClass'">{{ dicMap.partClass[row.partClass]||row.partClass }}</span>
            <span v-else-if="col.columnName==='creator'">{{ userNameMap[row.creator]||row.creator }}</span>
            <span v-else-if="col.columnName==='storePosition'||col.columnName==='workPosition'">{{ dirFullPath(row[col.columnName])||row[col.columnName]||'' }}</span>
            <span v-else>{{ row[col.columnName]??'' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="160" fixed="right">
          <template #default="{row}">
            <el-button link type="primary" size="small" @click="handleDetail(row)">详细信息</el-button>
            <el-button link type="warning" size="small" @click="handleEdit(row)">编辑</el-button>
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑工作区':'新增工作区'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-date-picker v-if="colDateFields.has(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-select v-else-if="f.columnname==='documentClass'" v-model="form[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in ddclList" :key="d.fileClassCode" :label="d.fileClassName" :value="d.fileClassCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='partClass'" v-model="form[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="(name,code) in dicMap.partClass" :key="code" :label="name" :value="code" />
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

    <!-- Detail Dialog -->
    <el-dialog v-model="detailVisible" title="详细信息" width="700px">
      <el-descriptions :column="2" border size="small">
        <el-descriptions-item v-for="f in editFields" :key="f.columnname" :label="f.chname">
          <template v-if="colDateFields.has(f.columnname)">{{ detailRow[f.columnname]?.split('T')[0]??'' }}</template>
          <template v-else-if="f.columnname==='documentClass'">{{ ddclNameMap[detailRow.documentClass]||detailRow.documentClass }}</template>
          <template v-else-if="f.columnname==='partClass'">{{ dicMap.partClass[detailRow.partClass]||detailRow.partClass }}</template>
          <template v-else-if="f.columnname==='creator'">{{ userNameMap[detailRow.creator]||detailRow.creator }}</template>
          <template v-else-if="f.columnname==='storePosition'||f.columnname==='workPosition'">{{ dirFullPath(detailRow[f.columnname])||detailRow[f.columnname]||'' }}</template>
          <template v-else>{{ detailRow[f.columnname]??'' }}</template>
        </el-descriptions-item>
      </el-descriptions>
      <template #footer><el-button @click="detailVisible=false">关闭</el-button></template>
    </el-dialog>

    <!-- Work Setting Dialog -->
    <el-dialog v-model="showWorkSetting" title="工作区设置" width="500px">
      <el-form label-width="100px">
        <el-form-item label="根目录路径">
          <el-input v-model="workRootPath" placeholder="例如：D:\PLMWorkSpace" />
        </el-form-item>
        <el-form-item label="完整路径预览">
          <el-input :model-value="fullWorkPath" disabled />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showWorkSetting=false">取消</el-button>
        <el-button type="primary" @click="saveWorkSetting">保存</el-button>
      </template>
    </el-dialog>

    <!-- Column Setting -->
    <el-dialog v-model="showColSetting" title="列设置" width="600px" @open="loadColSetting">
      <el-table :data="colSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="160" />
        <el-table-column prop="chname" label="中文名" width="130" />
        <el-table-column prop="isvisable" label="显示" width="100">
          <template #default="{row}"><el-switch v-model="row.isvisable" @change="toggleCol(row)" size="small" /></template>
        </el-table-column>
      </el-table>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "WorkSpace" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { storageLocal } from "@pureadmin/utils";
import { useRouter } from "vue-router";
import { http } from "@/utils/http";

const router = useRouter();

const loading=ref(false); const tableData=ref<any[]>([]); const selectedRows=ref<any[]>([]);
const filter=reactive({keyword:""}); const pagination=reactive({page:1,pageSize:20,total:0});
const tableConfig=ref<any[]>([]);
const visibleColumns=computed(()=>[...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex).filter(c=>c.isVisable));

const dialogVisible=ref(false); const isEdit=ref(false); const submitLoading=ref(false);
const formRef=ref<FormInstance>(); const editingId=ref(0);
const currentAccount=storageLocal().getItem<any>("user-info")?.username??"";
const currentAccountName=storageLocal().getItem<any>("user-info")?.nickname??"";
const todayStr=()=>{const d=new Date();return d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')+'-'+String(d.getDate()).padStart(2,'0')+'T00:00:00';};
// 工作区根路径配置
const showWorkSetting=ref(false);
const workRootPath=ref('');
const fullWorkPath=computed(()=>workRootPath.value?workRootPath.value+'\\'+currentAccount:'');
async function loadWorkConfig(){
  const r=await http.get<any>("/api/WorkConfig");
  if(r) workRootPath.value=r.rootPath||'';
}
async function saveWorkSetting(){
  await http.request("post","/api/WorkConfig",{data:{rootPath:workRootPath.value}});
  showWorkSetting.value=false;ElMessage.success('保存成功');
}

const initForm=():any=>({workName:"",objectId:null,objectVer:"",objectClass:"",documentClass:"",partClass:"",workDir:fullWorkPath.value,storePosition:"",workPosition:"",remark:"",state:"1",creator:currentAccountName,createDate:todayStr()});
const form=reactive<any>(initForm());
const colDateFields=new Set(['createDate']);
const editFields=ref<any[]>([]);
const ddclList=ref<any[]>([]);
const ddclNameMap=ref<Record<string,string>>({});
const dicMap=reactive<{partClass:Record<string,string>}>({partClass:{}});
const userNameMap=ref<Record<string,string>>({});
// PDDIR 目录全路径
const dirMap=new Map<string,any>();
const idMap=new Map<number,any>();

function dirFullPath(key?:string):string{
  if(!key) return '';
  let item=dirMap.get(key);
  if(!item){const n=Number(key);if(!isNaN(n)) item=idMap.get(n);}
  if(!item) return key;
  const parts:string[]=[];let cur=item;
  while(cur){parts.unshift(cur.dirName);cur=cur.pId&&idMap.has(cur.pId)?idMap.get(cur.pId):null;}
  return parts.join('/');
}

async function loadDictionaries(){
  const [ddclR,partR,usrR,pddirR]=await Promise.all([
    http.get<any>("/api/DDCL?pageSize=999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=零部件分类"),
    http.get<any>("/api/AUSR?pageSize=9999"),
    http.get<any>("/api/PDDIR?pageSize=9999")
  ]);
  if(ddclR.code===200){ddclList.value=ddclR.data.items||[];const m:Record<string,string>={};ddclList.value.forEach((d:any)=>m[d.fileClassCode]=d.fileClassName);ddclNameMap.value=m;}
  if(partR.code===200){const m:Record<string,string>={};partR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.partClass=m;}
  if(usrR.code===200){const m:Record<string,string>={};usrR.data.items.forEach((u:any)=>m[u.account]=u.accountName||u.account);userNameMap.value=m;}
  if(pddirR.code===200){
    dirMap.clear();idMap.clear();
    (pddirR.data.items||[]).forEach((d:any)=>{dirMap.set(d.dirCode,d);idMap.set(d.id,d);});
  }
}

function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const r=await http.get<any>("/api/PDMWORK/table-config");
  if(r.code===200) editFields.value=(r.data.columns||[]).filter((c:any)=>c.isVisable).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({...c,columnname:c.columnName,chname:c.chName,isreadonly:c.isReadonly,isNotNull:c.isNotNull||false}));
}

const detailVisible=ref(false); const detailRow=ref<any>({});
function handleDetail(row:any){router.push({path:"/mywork/workspace-detail",query:{id:row.id,workName:row.workName}});}

async function loadTableConfig(){
  const r=await http.get<any>("/api/PDMWORK/table-config");
  if(r.code===200) tableConfig.value=r.data.columns||[];
}
async function fetchData(){
  loading.value=true;
  try{
    const r=await http.get<any>("/api/PDMWORK",{params:{page:pagination.page,pageSize:pagination.pageSize,keyword:filter.keyword||undefined}});
    if(r.code===200){tableData.value=r.data.items||[];pagination.total=r.data.total;}
  }finally{loading.value=false;}
}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;fetchData();}
function handleReset(){filter.keyword="";handleSearch();}
function handleCreate(){if(!workRootPath.value){ElMessage.warning('请先设置工作区路径');showWorkSetting.value=true;return;}isEdit.value=false;Object.assign(form,initForm());dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingId.value=row.id;Object.assign(form,row);if(row.creator)form.creator=userNameMap.value[row.creator]||row.creator;dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){
  const ok=await formRef.value?.validate().catch(()=>false);if(!ok)return;
  submitLoading.value=true;
  try{
    const r=isEdit.value?await http.request<any>("put",`/api/PDMWORK/${editingId.value}`,{data:{...form}}):await http.request<any>("post","/api/PDMWORK",{data:{...form}});
    if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}
    else ElMessage.error(r.message||"保存失败");
  }catch(e:any){ElMessage.error(e?.message||"请求异常");}
  finally{submitLoading.value=false;}
}
async function handleDelete(row:any){
  await ElMessageBox.confirm(`确定删除 "${row.workName}"?`,"删除确认",{type:"warning"});
  const r=await http.request<any>("delete",`/api/PDMWORK/${row.id}`);
  if(r.code===200){ElMessage.success("删除成功");fetchData();}else ElMessage.error(r.message||"删除失败");
}
async function handleBatchDelete(){
  if(!selectedRows.value.length)return;
  await ElMessageBox.confirm(`确定删除${selectedRows.value.length}条?`,"批量删除",{type:"warning"});
  for(const r of selectedRows.value){await http.request<any>("delete",`/api/PDMWORK/${r.id}`);}
  ElMessage.success("删除成功");selectedRows.value=[];fetchData();
}

const showColSetting=ref(false); const colSettingData=ref<any[]>([]);
async function loadColSetting(){
  const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=PDMWORK");
  if(r.code===200) colSettingData.value=r.data.items||[];
}
async function toggleCol(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}
onMounted(()=>{loadTableConfig();loadDictionaries();loadWorkConfig();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
