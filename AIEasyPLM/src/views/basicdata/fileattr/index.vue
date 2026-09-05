<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="软件/文件类型/属性名" clearable @keyup.enter="handleSearch" style="width:240px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>
    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">文件属性</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="s=>selectedRows=s">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="camelName(col.columnName)"
          :label="col.chName" :width="col.colWidth" :min-width="col.colWidth||80" show-overflow-tooltip>
          <template #default="{row}">
            <el-tag v-if="col.columnName==='isUsed'" :type="row.isUsed?'success':'info'" size="small">{{ row.isUsed?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isFlag'" :type="row.isFlag?'warning':'info'" size="small">{{ row.isFlag?'是':'否' }}</el-tag>
            <span v-else-if="col.columnName==='createDate'">{{ row.createDate?.split('T')[0] }}</span>
            <span v-else>{{ row[camelName(col.columnName)]??'' }}</span>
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
          :page-sizes="[10,20,50,100]" :total="pagination.total"
          layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>
    <!-- Edit - ACLN-driven -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑':'新增'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="110px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-switch v-if="f.fieldType==='bool'" v-model="form[f.columnname]" :disabled="f.isreadonly" />
            <el-input-number v-else-if="f.fieldType==='int'" v-model="form[f.columnname]" :min="0" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" :type="f.columnname==='remark'?'textarea':undefined" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- Column Setting (shared component) -->
    <ReColumnSetting v-model:visible="showColSetting" api-prefix="/api/PDCNT" @changed="loadTableConfig" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "DataFileAttr" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { camelName } from "@/utils/camelCase";
import { getPdcntList, createPdcnt, updatePdcnt, deletePdcnt } from "@/api/pdcnt";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";

const loading=ref(false);const tableData=ref<any[]>([]);const selectedRows=ref<any[]>([]);
const PS_KEY='fileattr_pageSize';const filter=reactive({keyword:""});const pagination=reactive({page:1,pageSize:Number(localStorage.getItem(PS_KEY))||20,total:0});

async function fetchData(){loading.value=true;try{const r=await getPdcntList({page:pagination.page,pageSize:pagination.pageSize,keyword:filter.keyword||undefined});if(r.code===200){tableData.value=r.data.items;pagination.total=r.data.total;}}finally{loading.value=false;}}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}
function handleReset(){filter.keyword="";handleSearch();}

// ACLN-driven columns
const tableConfig=ref<any[]>([]);
const visibleColumns=computed(()=>[...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex).filter(c=>c.isVisable));
async function loadTableConfig(){const r=await http.get<any>("/api/PDCNT/table-config");if(r.code===200)tableConfig.value=r.data.columns||[];}

// ACLN-driven Edit
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);
const formRef=ref<FormInstance>();const editingId=ref(0);
const initForm=():any=>({id:0,exeName:"SOLIDWORKS",fileType:"",linesNo:"",fileAttr:"",fileAttrName:"",partAttr:"",partVerAttr:"",docAttr:"",otherAttr:"",codeRule:"",defaultValue:"",creator:"",remark:"",isUsed:true,isFlag:false});
const form=reactive<any>(initForm());
const editFields=ref<any[]>([]);
const boolFields=new Set(['isUsed','isFlag','IsUsed','IsFlag']);
const intFields=new Set(['displayindex','colwidth']);

function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const r=await http.get<any>("/api/PDCNT/table-config");
  if(r.code===200){
    editFields.value=(r.data.columns||[]).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({
      ...c,columnname:camelName(c.columnName),chname:c.chName,isreadonly:c.isReadOnly,isNotNull:c.isNotNull||false,
      fieldType:boolFields.has(c.columnName)?'bool':intFields.has(c.columnName)?'int':'text'
    }));
  }
}
function handleCreate(){isEdit.value=false;editingId.value=0;Object.assign(form,initForm());dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingId.value=row.id;Object.assign(form,initForm());Object.assign(form,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){
  try{await formRef.value?.validate();}catch{return;}
  submitLoading.value=true;
  try{
    const payload={...form};if(!isEdit.value)delete payload.id;
    const r=isEdit.value?await updatePdcnt(editingId.value,payload):await createPdcnt(payload);
    if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}else ElMessage.error(r.message);
  }catch{ElMessage.error("操作失败，请检查网络或后端服务");}finally{submitLoading.value=false;}
}
async function handleDelete(row:any){await ElMessageBox.confirm(`确定删除?`,"删除确认",{type:"warning"});await deletePdcnt(row.id);ElMessage.success("删除成功");fetchData();}
async function handleBatchDelete(){if(!selectedRows.value.length)return;await ElMessageBox.confirm(`确定删除${selectedRows.value.length}条?`,"批量删除",{type:"warning"});for(const r of selectedRows.value)await deletePdcnt(r.id);ElMessage.success("删除成功");selectedRows.value=[];fetchData();}

// Column Setting (shared component)
const showColSetting=ref(false);

onMounted(()=>{loadTableConfig();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
