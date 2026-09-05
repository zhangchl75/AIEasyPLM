<template>
  <div class="p-4">
    <el-card shadow="never" class="mb-4">
      <el-form :inline="true">
        <el-form-item label="关键词">
          <el-input v-model="filter.keyword" placeholder="发放单号/名称/说明" clearable @keyup.enter="handleSearch" style="width:240px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSearch">查询</el-button>
          <el-button @click="handleReset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div class="flex justify-between items-center mb-4">
        <div class="text-lg font-medium">发放单</div>
        <div class="flex gap-2">
          <el-button type="primary" @click="handleCreate">新增发放单</el-button>
          <el-button type="danger" :disabled="selectedRows.length===0" @click="handleBatchDelete">批量删除</el-button>
          <el-button @click="showColSetting=true">列设置</el-button>
        </div>
      </div>
      <el-table v-loading="loading" :data="tableData" border stripe @selection-change="s=>selectedRows=s" row-key="id" @row-dblclick="handleDetail">
        <el-table-column type="selection" width="45" />
        <el-table-column type="index" label="#" width="50" />
        <el-table-column v-for="col in visibleColumns" :key="col.columnname" :prop="col.columnname" :label="col.chname" :min-width="col.colwidth||100" show-overflow-tooltip>
          <template #default="{ row }">
            <el-tag v-if="col.columnname==='state'" size="small" :type="row.state==='PDM_STATE1'?'info':row.state==='PDM_STATE4'?'success':'warning'">{{ stateName(row.state) }}</el-tag>
            <span v-else-if="col.columnname==='sender'||col.columnname==='receiver'||col.columnname==='creator'">{{ userMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
            <span v-else-if="isDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
            <span v-else>{{ row[col.columnname] ?? '' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="180" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleDetail(row)">详情</el-button>
            <el-button link type="primary" size="small" :disabled="row.state!=='PDM_STATE1'" @click="handleEdit(row)">编辑</el-button>
            <el-button link type="danger" size="small" :disabled="row.state!=='PDM_STATE1'" @click="handleDelete(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <div class="mt-4 flex justify-end">
        <el-pagination v-model:current-page="pagination.page" v-model:page-size="pagination.pageSize" :page-sizes="[20,50,100]" :total="pagination.total" layout="total,sizes,prev,pager,next,jumper" @size-change="handleSizeChange" @current-change="handlePageChange" />
      </div>
    </el-card>

    <el-dialog v-model="dialogVisible" :title="isEdit?'编辑发放单':'新增发放单'" width="550px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-select v-if="f.columnname==='sender'||f.columnname==='receiver'" v-model="form[f.columnname]" clearable filterable style="width:100%">
              <el-option v-for="u in userList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-date-picker v-else-if="isDateCol(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer><el-button @click="dialogVisible=false">取消</el-button><el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button></template>
    </el-dialog>

    <ReColumnSetting v-model:visible="showColSetting" api-prefix="/api/PSND" @changed="loadTableConfig" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProductRelease" });
import { ref, reactive, computed, onMounted } from "vue";
import { useRouter } from "vue-router";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import ReColumnSetting from "@/components/ReColumnSetting/index.vue";
import { getTableConfig, getList, create, update, remove, type PsndDto } from "@/api/psnd";

const router = useRouter();
const loading = ref(false); const tableData = ref<PsndDto[]>([]); const selectedRows = ref<PsndDto[]>([]);
const filter = reactive({ keyword: "" });
const PS_KEY = "psnd_pageSize";
const pagination = reactive({ page: 1, pageSize: Number(localStorage.getItem(PS_KEY)) || 20, total: 0 });
const tableConfig = ref<any[]>([]);
const visibleColumns = computed(() => [...tableConfig.value].sort((a,b)=>a.displayindex-b.displayindex).filter(c=>c.isvisable));

const userMap = ref<Record<string,string>>({}); const userList = ref<any[]>([]);
const dicState = ref<any[]>([]);

async function loadDic() {
  const [r1, r2] = await Promise.all([
    http.get<any>("/api/AUSR?pageSize=9999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=生命周期状态"),
  ]);
  if (r1.code===200) { const m: Record<string,string>={}; (r1.data.items||[]).forEach((u:any)=>m[u.account]=u.accountName||u.account); userMap.value=m; userList.value=r1.data.items||[]; }
  if (r2.code===200) dicState.value=r2.data.items||[];
}
function stateName(s?:string) { const f = dicState.value.find((d:any)=>d.dicCode===s); return f?.dicName||s||'-'; }
const dateFields = new Set(["sendDate","receiveDate","indate","createDate"]);
function isDateCol(n:string) { return dateFields.has(n); }

async function loadTableConfig() { try { const r=await getTableConfig(); if(r.code===200){ const raw=Array.isArray(r.data)?r.data:(r.data?.columns||[]); tableConfig.value=raw.map((c:any)=>({...c,columnname:camelName(c.columnname||c.columnName||''),isvisable:c.isvisable??true,displayindex:c.displayindex??0})); } } catch { tableConfig.value=[]; } }
async function fetchData() { loading.value=true; try { const r=await getList({page:pagination.page,pageSize:pagination.pageSize,keyword:filter.keyword||undefined}); if(r.code===200){ tableData.value=(r.data.items||[]).map(toCamelKeys); pagination.total=r.data.total; } } finally { loading.value=false; } }
function handleSearch(){ pagination.page=1; fetchData(); }
function handlePageChange(){ fetchData(); }
function handleSizeChange(){ pagination.page=1; localStorage.setItem(PS_KEY,String(pagination.pageSize)); fetchData(); }
function handleReset(){ filter.keyword=""; handleSearch(); }
function handleDetail(row:PsndDto){ router.push({name:"ProductReleaseDetail",query:{id:row.id}}); }

const dialogVisible=ref(false); const isEdit=ref(false); const submitLoading=ref(false); const formRef=ref<FormInstance>(); const editingId=ref(0); const editFields=ref<any[]>([]);
const initForm=():any=>({sendCode:"SN"+new Date().toISOString().replace(/[^0-9]/g,'').slice(0,14),sendName:"",sendDesc:"",sender:"",receiver:"",receiveDepart:"",sendLevel:"",remark:""});
const form=reactive<any>(initForm());
function editRules(f:any){ return f.isnotnull||f.isNotNull?[{required:true,message:f.chname+"不能为空",trigger:"blur"}]:[]; }
async function loadEditFields(){ try { const r=await getTableConfig(); if(r.code===200){ const all=(r.data.columns||[]).filter((c:any)=>{ const cn=(c.columnname||'').toLowerCase(); return cn!=='id'&&cn!=='creator'&&cn!=='createdate'&&cn!=='flowcode'&&cn!=='state'; });
editFields.value=all.filter((c:any)=>!c.isreadonly||['sendcode','sendname'].includes((c.columnname||'').toLowerCase())).sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0)).map((c:any)=>({...c,columnname:camelName(c.columnname||''),chname:c.chname,isreadonly:c.isreadonly,isnotnull:c.isnotnull||c.isNotNull||false,defaultvalue:c.defaultvalue??c.DefaultValue??null}));
if(!isEdit.value){ editFields.value.forEach((f:any)=>{ if(f.defaultvalue!=null&&f.defaultvalue!==''&&(form[f.columnname]===undefined||form[f.columnname]===null||form[f.columnname]==='')) form[f.columnname]=f.defaultvalue; }); } } } catch { editFields.value=[]; } }
function handleCreate(){ isEdit.value=false; Object.assign(form,initForm()); dialogVisible.value=true; }
function handleEdit(row:PsndDto){ isEdit.value=true; editingId.value=row.id; Object.assign(form,toCamelKeys(row)); dialogVisible.value=true; }
function resetForm(){ formRef.value?.resetFields(); }
async function handleSubmit(){ const ok=await formRef.value?.validate().catch(()=>false); if(!ok) return; submitLoading.value=true; try { const payload:any={}; for(const k of Object.keys(form)) if(form[k]!==undefined){ payload[k[0].toUpperCase()+k.slice(1)]=form[k]; } if(!payload.SendCode) payload.SendCode="SN"+new Date().toISOString().replace(/[^0-9]/g,'').slice(0,14); if(!payload.State) payload.State="PDM_STATE1"; if(isEdit.value){ delete payload.Id; delete payload.SendCode; delete payload.Creator; delete payload.CreateDate; delete payload.FlowCode; const r=await update(editingId.value,payload); if(r.code===200){ ElMessage.success("修改成功"); dialogVisible.value=false; fetchData(); } else ElMessage.error(r.message); } else { const r=await create(payload); if(r.code===200){ ElMessage.success("新增成功"); dialogVisible.value=false; fetchData(); } else ElMessage.error(r.message); } } catch(e:any){ ElMessage.error(e?.message||"请求异常"); } finally { submitLoading.value=false; } }
async function handleDelete(row:PsndDto){ await ElMessageBox.confirm(`确定删除发放单"${row.sendName}"?`,"删除确认",{type:"warning"}); const r=await remove(row.id); if(r.code===200){ ElMessage.success("删除成功"); fetchData(); } else ElMessage.error(r.message); }
async function handleBatchDelete(){ if(!selectedRows.value.length) return; await ElMessageBox.confirm(`确定删除${selectedRows.value.length}个发放单?`,"批量删除",{type:"warning"}); let f=0; for(const rw of selectedRows.value){ const r=await remove(rw.id); if(r.code!==200) f++; } ElMessage.success(`完成${f>0?'，'+f+'条失败':''}`); selectedRows.value=[]; fetchData(); }
const showColSetting=ref(false);
onMounted(()=>{ loadTableConfig(); loadDic(); fetchData(); });
</script>
<style scoped>.p-4{padding:16px}.mb-4{margin-bottom:16px}.mt-4{margin-top:16px}.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}</style>
