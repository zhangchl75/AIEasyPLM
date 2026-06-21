<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="编号/名称" clearable @keyup.enter="handleSearch" style="width:200px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>
    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">部门管理</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe highlight-current-row @selection-change="s=>selectedRows=s" @current-change="r=>currentRow=r" row-key="depNo">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column label="层级" width="80" prop="hierarchy" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :min-width="col.colWidth||80" show-overflow-tooltip>
          <template #default="{row}">
            <el-tag v-if="col.columnName==='state'" :type="row.state==='1'?'success':'info'" size="small">{{ row.state==='1'?'启用':'停用' }}</el-tag>
            <span v-else>{{ row[col.columnName]??'' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="140" fixed="right">
          <template #default="{row}">
            <el-button link type="primary" size="small" @click="handleEdit(row)">编辑</el-button>
            <el-button link type="danger" size="small" @click="handleDelete(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div class="mt-4 flex justify-end">
        <el-pagination v-model:current-page="pagination.page" v-model:page-size="pagination.pageSize"
          :page-sizes="[50,100,200]" :total="pagination.total"
          layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>
    <!-- Edit - ACLN-driven -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑部门':'新增部门'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-select v-if="f.columnname==='pNo'" v-model="form[f.columnname]" clearable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in deptOptions" :key="d.depNo" :label="d.hierarchy+' '+d.depName" :value="d.depNo" />
            </el-select>
            <el-date-picker v-else-if="colDateFields.has(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>
    <!-- Column Setting -->
    <el-dialog v-model="showColSetting" title="列设置 — 部门管理(HDEP)" width="600px" @open="loadColSetting">
      <p class="mb-3">共 {{ colSettingData.length }} 条</p>
      <el-table :data="colSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="160" />
        <el-table-column prop="chname" label="中文名" width="130" />
        <el-table-column prop="isvisable" label="显示" width="100">
          <template #default="{row}"><el-switch v-model="row.isvisable" @change="toggleCol(row)" size="small" /></template>
        </el-table-column>
      </el-table>
      <template #footer><el-button @click="showColSetting=false">关闭</el-button></template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "DataDept" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { storageLocal } from "@pureadmin/utils";
import { getHdepList, createHdep, updateHdep, deleteHdep } from "@/api/hdep";

const loading=ref(false);const tableData=ref<any[]>([]);const selectedRows=ref<any[]>([]);const currentRow=ref<any>(null);
const PS_KEY='hdep_pageSize';const filter=reactive({keyword:""});const pagination=reactive({page:1,pageSize:100,total:0});
const tableConfig=ref<any[]>([]);const visibleColumns=computed(()=>[...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex).filter(c=>c.isVisable));
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);const formRef=ref<FormInstance>();const editingId=ref("");
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";
const currentAccountName = storageLocal().getItem<any>("user-info")?.nickname ?? "";
function nowString(){const d=new Date();return d.getFullYear()+'-'+String(d.getMonth()+1).padStart(2,'0')+'-'+String(d.getDate()).padStart(2,'0')+'T'+String(d.getHours()).padStart(2,'0')+':'+String(d.getMinutes()).padStart(2,'0')+':'+String(d.getSeconds()).padStart(2,'0');}
const initForm=():any=>({depNo:"",depName:"",state:"1",createTime:nowString(),creator:currentAccountName,pNo:"",remark:""});
const form=reactive<any>(initForm());
const colDateFields=new Set(['createTime']);
const deptOptions=ref<any[]>([]);

// Hierarchy computation
function computeHierarchy(items:any[]){
  const map=new Map<string,any>(); items.forEach(i=>map.set(i.depNo,i));
  const children=new Map<string,any[]>(); items.forEach(i=>{const p=i.pNo||'';if(!children.has(p))children.set(p,[]);children.get(p)!.push(i);});
  function walk(pNo:string,prefix:string,counter:Record<string,number>){
    const list=children.get(pNo)||[];
    list.forEach((item,idx)=>{
      const num=String(idx+1);
      const hier=prefix?prefix+'.'+num:num;
      item.hierarchy=hier;
      const childPNo=item.depNo;
      if(children.has(childPNo)) walk(childPNo,hier,{});
    });
  }
  // Find roots: items whose pNo doesn't exist as a depNo
  const allDepNos=new Set(items.map(i=>i.depNo));
  const roots=items.filter(i=>!i.pNo||!allDepNos.has(i.pNo));
  // If no clear roots, treat items with unique pNo as roots
  if(roots.length===0){
    const rootPNo=new Set(items.map(i=>i.pNo).filter(Boolean));
    rootPNo.forEach(pNo=>{if(!allDepNos.has(pNo!)) roots.push(...items.filter(i=>i.pNo===pNo));});
  }
  // Sort roots by depNo for consistent ordering
  roots.sort((a,b)=>(a.depNo||'').localeCompare(b.depNo||''));
  roots.forEach((item,idx)=>{
    item.hierarchy=String(idx+1);
    walk(item.depNo,String(idx+1),{});
  });
  // Remaining items not reached (shouldn't happen)
  items.forEach(i=>{if(!i.hierarchy) i.hierarchy='-';});
}

async function loadTableConfig(){const r=await http.get<any>("/api/HDEP/table-config");if(r.code===200)tableConfig.value=r.data.columns||[];}
async function fetchData(){
  loading.value=true;
  try{
    // Fetch all for hierarchy computation
    const r=await getHdepList({page:1,pageSize:999,keyword:filter.keyword||undefined});
    if(r.code===200){
      const items=r.data.items||[];
      computeHierarchy(items);
      pagination.total=items.length;
      // Client-side pagination
      const start=(pagination.page-1)*pagination.pageSize;
      tableData.value=items.slice(start,start+pagination.pageSize);
    }
  }finally{loading.value=false;}
}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}
function handleReset(){filter.keyword="";handleSearch();}

// Get all depts for PNo dropdown
async function loadDeptOptions(){
  const r=await getHdepList({page:1,pageSize:999});
  if(r.code===200){
    const items=r.data.items||[];
    computeHierarchy(items);
    deptOptions.value=items.sort((a,b)=>(a.hierarchy||'').localeCompare(b.hierarchy||''));
  }
}

// ACLN-driven Edit
const editFields=ref<any[]>([]);
function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const r=await http.get<any>("/api/HDEP/table-config");
  if(r.code===200){
    editFields.value=(r.data.columns||[]).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({
      ...c,columnname:c.columnName,chname:c.chName,isreadonly:c.isReadonly,isNotNull:c.isNotNull||false,
      fieldType:'text'
    }));
  }
  loadDeptOptions();
}
function handleCreate(){isEdit.value=false;const f=initForm();if(currentRow.value?.depNo)f.pNo=currentRow.value.depNo;Object.assign(form,f);dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingId.value=row.depNo;Object.assign(form,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){
  try{
    await formRef.value?.validate();
  }catch{ElMessage.warning('请完善必填字段');return;}
  submitLoading.value=true;
  try{
    const r=isEdit.value?await updateHdep(editingId.value,{...form}):await createHdep({...form});
    if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}
    else ElMessage.error(r.message||'保存失败');
  }catch(e:any){ElMessage.error(e?.message||'请求异常，请检查网络或后端服务');}
  finally{submitLoading.value=false;}
}
function hasChildren(depNo:string){return tableData.value.some(d=>d.pNo===depNo);}
async function handleDelete(row:any){
  if(hasChildren(row.depNo)){ElMessage.warning(`"${row.depName}" 存在子部门，无法删除`);return;}
  await ElMessageBox.confirm(`确定删除 "${row.depName}"?`,"删除确认",{type:"warning"});await deleteHdep(row.depNo);ElMessage.success("删除成功");fetchData();
}
async function handleBatchDelete(){
  if(!selectedRows.value.length)return;
  const withChildren=selectedRows.value.filter(r=>hasChildren(r.depNo));
  if(withChildren.length>0){ElMessage.warning(`以下部门存在子项，无法删除：${withChildren.map(r=>r.depName).join('、')}`);return;}
  await ElMessageBox.confirm(`确定删除${selectedRows.value.length}条?`,"批量删除",{type:"warning"});
  for(const r of selectedRows.value)await deleteHdep(r.depNo);ElMessage.success("删除成功");selectedRows.value=[];fetchData();
}

const showColSetting=ref(false);const colSettingData=ref<any[]>([]);
async function loadColSetting(){const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=HDEP");if(r.code===200)colSettingData.value=(r.data.items||[]).sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0));}
async function toggleCol(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}
onMounted(()=>{loadTableConfig();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mb-3{margin-bottom:12px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
