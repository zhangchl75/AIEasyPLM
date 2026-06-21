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
        <el-table-column v-for="col in visibleColumns" :key="col.columnName" :prop="col.columnName"
          :label="col.chName" :width="col.colWidth" :min-width="col.colWidth||80" show-overflow-tooltip>
          <template #default="{row}">
            <el-tag v-if="col.columnName==='isUsed'" :type="row.isUsed?'success':'info'" size="small">{{ row.isUsed?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='isFlag'" :type="row.isFlag?'warning':'info'" size="small">{{ row.isFlag?'是':'否' }}</el-tag>
            <span v-else-if="col.columnName==='createDate'">{{ row.createDate?.split('T')[0] }}</span>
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
          :page-sizes="[10,20,50,100]" :total="pagination.total"
          layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑':'新增'" width="700px" @close="resetForm">
      <el-form ref="formRef" :model="form" label-width="110px" class="edit-form-grid">
        <el-form-item label="软件名称"><el-input v-model="form.exeName" /></el-form-item>
        <el-form-item label="文件类型"><el-input v-model="form.fileType" /></el-form-item>
        <el-form-item label="行号"><el-input v-model="form.linesNo" /></el-form-item>
        <el-form-item label="文件属性"><el-input v-model="form.fileAttr" /></el-form-item>
        <el-form-item label="文件属性名称"><el-input v-model="form.fileAttrName" /></el-form-item>
        <el-form-item label="零件属性"><el-input v-model="form.partAttr" /></el-form-item>
        <el-form-item label="零件版本属性"><el-input v-model="form.partVerAttr" /></el-form-item>
        <el-form-item label="文档属性"><el-input v-model="form.docAttr" /></el-form-item>
        <el-form-item label="其他属性"><el-input v-model="form.otherAttr" /></el-form-item>
        <el-form-item label="编码规则"><el-input v-model="form.codeRule" /></el-form-item>
        <el-form-item label="默认值"><el-input v-model="form.defaultValue" /></el-form-item>
        <el-form-item label="创建人"><el-input v-model="form.creator" /></el-form-item>
        <el-form-item label="备注"><el-input v-model="form.remark" type="textarea" /></el-form-item>
        <el-form-item label="启用"><el-switch v-model="form.isUsed" /></el-form-item>
        <el-form-item label="标记"><el-switch v-model="form.isFlag" /></el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>
    <!-- Column Setting -->
    <el-dialog v-model="showColSetting" title="列设置 — 文件属性(PDCNT)" width="600px" @open="loadColSetting">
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
defineOptions({ name: "DataFileAttr" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getPdcntList, createPdcnt, updatePdcnt, deletePdcnt } from "@/api/pdcnt";

const loading=ref(false);const tableData=ref<any[]>([]);const selectedRows=ref<any[]>([]);
const PS_KEY='fileattr_pageSize';const filter=reactive({keyword:""});const pagination=reactive({page:1,pageSize:Number(localStorage.getItem(PS_KEY))||20,total:0});
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);
const formRef=ref<FormInstance>();const editingId=ref(0);
const initForm=()=>({exeName:"SOLIDWORKS",fileType:"",linesNo:"",fileAttr:"",fileAttrName:"",partAttr:"",partVerAttr:"",docAttr:"",otherAttr:"",codeRule:"",defaultValue:"",creator:"",remark:"",isUsed:true,isFlag:false});
const form=reactive<any>(initForm());

async function fetchData(){loading.value=true;try{const r=await getPdcntList({page:pagination.page,pageSize:pagination.pageSize,keyword:filter.keyword||undefined});if(r.code===200){tableData.value=r.data.items;pagination.total=r.data.total;}}finally{loading.value=false;}}
function handleSearch(){pagination.page=1;fetchData();}
function handlePageChange(){fetchData();}
function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}
function handleReset(){filter.keyword="";handleSearch();}
function handleCreate(){isEdit.value=false;Object.assign(form,initForm());dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingId.value=row.id;Object.assign(form,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){const ok=await formRef.value?.validate().catch(()=>false);if(!ok)return;submitLoading.value=true;try{const r=isEdit.value?await updatePdcnt(editingId.value,{...form}):await createPdcnt({...form});if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}else ElMessage.error(r.message);}finally{submitLoading.value=false;}}
async function handleDelete(row:any){await ElMessageBox.confirm(`确定删除?`,"删除确认",{type:"warning"});await deletePdcnt(row.id);ElMessage.success("删除成功");fetchData();}
async function handleBatchDelete(){if(!selectedRows.value.length)return;await ElMessageBox.confirm(`确定删除${selectedRows.value.length}条?`,"批量删除",{type:"warning"});for(const r of selectedRows.value)await deletePdcnt(r.id);ElMessage.success("删除成功");selectedRows.value=[];fetchData();}
// ACLN-driven columns
const tableConfig=ref<any[]>([]);
const visibleColumns=computed(()=>[...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex).filter(c=>c.isVisable));
async function loadTableConfig(){const r=await http.get<any>("/api/PDCNT/table-config");if(r.code===200)tableConfig.value=r.data.columns||[];}
// Column Setting
const showColSetting=ref(false);const colSettingData=ref<any[]>([]);
async function loadColSetting(){const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=PDCNT");if(r.code===200)colSettingData.value=(r.data.items||[]).sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0));}
async function toggleCol(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}
onMounted(()=>{loadTableConfig();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
