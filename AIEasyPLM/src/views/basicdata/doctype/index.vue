<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="代码/名称/后缀" clearable @keyup.enter="handleSearch" style="width:200px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>
    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">文档类型</div>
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
            <el-tag v-if="col.columnName==='typeFlag'" :type="row.typeFlag?'success':'info'" size="small">{{ row.typeFlag?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='useOpenSoft'" :type="row.useOpenSoft?'success':'info'" size="small">{{ row.useOpenSoft?'是':'否' }}</el-tag>
            <el-tag v-else-if="col.columnName==='useSoftFlag'" :type="row.useSoftFlag?'warning':'info'" size="small">{{ row.useSoftFlag?'是':'否' }}</el-tag>
            <img v-else-if="col.columnName==='typPic' && row.typPic" :src="'data:image/png;base64,'+row.typPic" style="height:40px;max-width:60px;object-fit:contain;cursor:pointer" @click="previewImage(row.typPic)" />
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
    <!-- Edit - ACLN-driven -->
    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑文档类型':'新增文档类型'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="110px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <template v-if="f.columnname==='TypPic'||f.columnname==='typPic'">
              <div style="display:flex;gap:8px;width:100%;align-items:center">
                <el-input v-model="form[f.columnname]" :readonly="f.isreadonly" placeholder="图片文件名或路径" style="flex:1" />
                <el-button @click="handleSelectImage">选择图片</el-button>
                <img v-if="form.typPic" :src="'data:image/png;base64,'+form.typPic" style="height:36px;width:36px;object-fit:contain;border:1px solid #dcdfe6;border-radius:4px" @click="previewImage(form.typPic)" />
              </div>
            </template>
            <el-switch v-else-if="f.fieldType==='bool'" v-model="form[f.columnname]" :disabled="f.isreadonly" />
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
    <!-- Column Setting -->
    <el-dialog v-model="showColSetting" title="列设置" width="600px" @open="loadColSetting">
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
defineOptions({ name: "DataDocType" });
import { ref, reactive, computed, onMounted } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getDdtpList, createDdtp, updateDdtp, deleteDdtp } from "@/api/ddtp";

const loading=ref(false);const tableData=ref<any[]>([]);const selectedRows=ref<any[]>([]);
const PS_KEY='doctype_pageSize';const filter=reactive({keyword:""});const pagination=reactive({page:1,pageSize:Number(localStorage.getItem(PS_KEY))||20,total:0});
const tableConfig=ref<any[]>([]);const visibleColumns=computed(()=>[...tableConfig.value].sort((a,b)=>a.displayIndex-b.displayIndex).filter(c=>c.isVisable));
const dialogVisible=ref(false);const isEdit=ref(false);const submitLoading=ref(false);const formRef=ref<FormInstance>();const editingId=ref("");
const initForm=()=>({fileTypeCode:"",fileTypeCodeName:"",suffix:"",openSoft:"",previewSoftPath:"",remark:"",typeFlag:false,useOpenSoft:false,useSoftFlag:false,typPic:""});
const form=reactive<any>(initForm());

// ACLN-driven Edit
const editFields=ref<any[]>([]);
const boolFields=new Set(['typeFlag','useOpenSoft','useSoftFlag','TypeFlag','useOpenSoft','useSoftFlag']);
const intFields=new Set([]);
function editRules(f:any){return f.isNotNull?[{required:true,message:f.chname+'不能为空',trigger:'blur'}]:[];}
async function loadEditFields(){
  const r=await http.get<any>("/api/DDTP/table-config");
  if(r.code===200){
    editFields.value=(r.data.columns||[]).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({
      ...c,columnname:c.columnName,chname:c.chName,isreadonly:c.isReadonly,isNotNull:c.isNotNull||false,
      fieldType:boolFields.has(c.columnName)?'bool':intFields.has(c.columnName)?'int':'text'
    }));
  }
}

async function loadTableConfig(){const r=await http.get<any>("/api/DDTP/table-config");if(r.code===200)tableConfig.value=r.data.columns||[];}
async function fetchData(){loading.value=true;try{const r=await getDdtpList({page:pagination.page,pageSize:pagination.pageSize,keyword:filter.keyword||undefined});if(r.code===200){tableData.value=r.data.items;pagination.total=r.data.total;}}finally{loading.value=false;}}
function handleSearch(){pagination.page=1;fetchData();}function handlePageChange(){fetchData();}function handleSizeChange(){pagination.page=1;localStorage.setItem(PS_KEY,String(pagination.pageSize));fetchData();}function handleReset(){filter.keyword="";handleSearch();}
function handleSelectImage(){const input=document.createElement('input');input.type='file';input.accept='image/*';input.onchange=(e:Event)=>{const file=(e.target as HTMLInputElement).files?.[0];if(!file)return;const reader=new FileReader();reader.onload=()=>form.typPic=(reader.result as string).split(',')[1];reader.readAsDataURL(file);};input.click();}
function previewImage(b64:string){const url='data:image/png;base64,'+b64;window.open(url,'_blank');}
function handleCreate(){isEdit.value=false;Object.assign(form,initForm());dialogVisible.value=true;}
function handleEdit(row:any){isEdit.value=true;editingId.value=row.fileTypeCode;Object.assign(form,row);dialogVisible.value=true;}
function resetForm(){formRef.value?.resetFields();}
async function handleSubmit(){const ok=await formRef.value?.validate().catch(()=>false);if(!ok)return;submitLoading.value=true;try{const r=isEdit.value?await updateDdtp(editingId.value,{...form}):await createDdtp({...form});if(r.code===200){ElMessage.success(isEdit.value?"修改成功":"新增成功");dialogVisible.value=false;fetchData();}else ElMessage.error(r.message);}finally{submitLoading.value=false;}}
async function handleDelete(row:any){await ElMessageBox.confirm(`确定删除 "${row.fileTypeCodeName}"?`,"删除确认",{type:"warning"});await deleteDdtp(row.fileTypeCode);ElMessage.success("删除成功");fetchData();}
async function handleBatchDelete(){if(!selectedRows.value.length)return;await ElMessageBox.confirm(`确定删除${selectedRows.value.length}条?`,"批量删除",{type:"warning"});for(const r of selectedRows.value)await deleteDdtp(r.fileTypeCode);ElMessage.success("删除成功");selectedRows.value=[];fetchData();}

const showColSetting=ref(false);const colSettingData=ref<any[]>([]);
async function loadColSetting(){const r=await http.get<any>("/api/ACLN?pageSize=500&tableName=DDTP");if(r.code===200)colSettingData.value=(r.data.items||[]).sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0));}
async function toggleCol(col:any){await http.request("put",`/api/ACLN/${col.id}`,{data:col});loadTableConfig();}
onMounted(()=>{loadTableConfig();fetchData();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mb-3{margin-bottom:12px}.mt-4{margin-top:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
