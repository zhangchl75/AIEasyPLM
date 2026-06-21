<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="代码/名称" clearable @keyup.enter="handleSearch" style="width:200px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>
    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">文档分类</div>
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
            <span>{{ row[col.columnName]??'' }}</span>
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
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑文档分类':'新增文档分类'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-input v-model="form[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>
    <!-- Column Setting -->
    <el-dialog v-model="showColSetting" title="列设置 — 文档分类(DDCL)" width="600px" @open="loadColSetting">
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
defineOptions({ name: "DataDocCategory" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getDdclList, createDdcl, updateDdcl, deleteDdcl } from "@/api/ddcl";

const loading=ref(false);const tableData=ref<any[]>([]);const selectedRows=ref<any[]>([]);
const PS_KEY='ddcl_pageSize';const filter=reactive({keyword:""});const pagination=reactive({page:1,pageSize:Number(localStorage.getItem(PS_KEY))||20,total:0});
const tableConfig=ref<any[]>([]);const visibleColumns=computed(()=>[...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex).filter(c=>c.isVisable));
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);const formRef=ref<FormInstance>();const editingId=ref("");
const initForm=():any=>({fileClassCode:"",fileClassName:"",fileTypeCode:"",tmCode:"",preVer:"",startVer:"",stepSize:"",remark:""});
const form=reactive<any>(initForm());

// ACLN-driven Edit
const editFields=ref<any[]>([]);
function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const r=await http.get<any>("/api/DDCL/table-config");
  if(r.code===200){
    editFields.value=(r.data.columns||[]).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({
      ...c,columnname:c.columnName,chname:c.chName,isreadonly:c.isReadonly,isNotNull:c.isNotNull||false,
      fieldType:'text'
    }));
  }
}

async function loadTableConfig(){const r=await http.get<any>("/api/DDCL/table-config");if(r.code===200)tableConfig.value=r.data.columns||[];}
async function fetchData(){loading.value=true;try{const r=await getDdclList({page:pagination.page,pageSize:pagination.pageSize,keyword:filter.keyword||undefined});if(r.code===200){tableData.value=r.data.items;pagination.total=r.data.total;}}finally{loading.value=false;}}
function handleSearch(){pagination.page=1;fetchData();}function handlePageChange(){fetchData();}function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}function handleReset(){filter.keyword="";handleSearch();}
function handleCreate(){isEdit.value=false;Object.assign(form,initForm());dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingId.value=row.fileClassCode;Object.assign(form,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){const ok=await formRef.value?.validate().catch(()=>false);if(!ok)return;submitLoading.value=true;try{const r=isEdit.value?await updateDdcl(editingId.value,{...form}):await createDdcl({...form});if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}else ElMessage.error(r.message);}finally{submitLoading.value=false;}}
async function handleDelete(row:any){await ElMessageBox.confirm(`确定删除 "${row.fileClassName}"?`,"删除确认",{type:"warning"});await deleteDdcl(row.fileClassCode);ElMessage.success("删除成功");fetchData();}
async function handleBatchDelete(){if(!selectedRows.value.length)return;await ElMessageBox.confirm(`确定删除${selectedRows.value.length}条?`,"批量删除",{type:"warning"});for(const r of selectedRows.value)await deleteDdcl(r.fileClassCode);ElMessage.success("删除成功");selectedRows.value=[];fetchData();}

const showColSetting=ref(false);const colSettingData=ref<any[]>([]);
async function loadColSetting(){const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=DDCL");if(r.code===200)colSettingData.value=(r.data.items||[]).sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0));}
async function toggleCol(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}
onMounted(()=>{loadTableConfig();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mb-3{margin-bottom:12px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
