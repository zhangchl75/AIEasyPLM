<template>
  <div class="p-4">
    <el-button @click="$router.back()" class="mb-4">← 返回任务列表</el-button>
    <!-- Task Info Card -->
    <el-card shadow="never" class="mb-4" v-loading="loading">
      <template #header>
        <div class="flex justify-between items-center">
          <span class="text-lg font-medium">任务详情 — {{ task.taskName || task.taskCode || '#'+task.id }}</span>
          <div class="flex gap-2">
            <el-button v-if="canAccept" type="success" @click="handleAccept">接受任务</el-button>
            <el-button v-if="task.state==='PDM_TASKSTATE1'" type="danger" @click="handleCancelSend">取消派送</el-button>
            <el-button type="warning" @click="showReport=true">添加汇报</el-button>
          </div>
        </div>
      </template>
      <el-descriptions :column="2" border size="small">
        <el-descriptions-item v-for="f in editFields" :key="f.columnname" :label="f.chname">
          <template v-if="f.columnname==='taskClass'">{{ dicMap.taskClass[task.taskClass]||task.taskClass }}</template>
          <template v-else-if="f.columnname==='taskLevel'">{{ dicMap.taskLevel[task.taskLevel]||task.taskLevel }}</template>
          <template v-else-if="f.columnname==='state'">{{ dicMap.state[task.state]||task.state }}</template>
          <template v-else-if="f.columnname==='sender'">{{ userNameMap[task.sender]||task.sender }}</template>
          <template v-else-if="f.columnname==='receiver'">{{ userNameMap[task.receiver]||task.receiver }}</template>
          <template v-else-if="f.columnname==='toReporter'">{{ userNameMap[task.toReporter]||task.toReporter }}</template>
          <template v-else-if="f.columnname==='creator'">{{ userNameMap[task.creator]||task.creator }}</template>
          <template v-else-if="colDateFields.has(f.columnname)">{{ task[f.columnname]?.split('T')[0]??'' }}</template>
          <template v-else-if="f.columnname==='isComplete'">{{ task.isComplete?'已完成':'未完成' }}</template>
          <template v-else>{{ task[f.columnname]??'' }}</template>
        </el-descriptions-item>
      </el-descriptions>
    </el-card>

    <!-- Attachments -->
    <el-card shadow="never" class="mb-4">
      <AttachmentPanel ath-class="PTASK" :object-id="taskId" />
    </el-card>

    <!-- Reports Card -->
    <el-card shadow="never">
      <template #header>
        <div class="flex justify-between items-center">
          <span class="text-base font-medium">汇报记录 ({{ reports.length }})</span>
          <el-button type="primary" size="small" @click="showReport=true">添加汇报</el-button>
          <el-button type="warning" size="small" @click="handleMarkAllRead">全部已读</el-button>
        </div>
      </template>
      <el-timeline v-if="reports.length">
        <el-timeline-item v-for="r in reports" :key="r.id" :timestamp="r.reportDate?.split('T')[0]" placement="top"
          :color="r.isRead?'#409eff':'#f56c6c'">
          <el-card shadow="hover" size="small">
            <div class="flex justify-between items-start">
              <div class="flex-1">
                <div class="font-medium mb-1">
                  <el-tag size="small" :type="r.isComplete?'success':'warning'">{{ r.isComplete?'已完成':'进行中' }}</el-tag>
                  <span class="ml-2">进度：{{ r.reportProcess||'-' }}</span>
                </div>
                <div class="text-sm text-gray-600">{{ r.reportDesc }}</div>
              </div>
              <div class="text-right">
                <div class="text-xs text-gray-400 mb-1">
                  汇报人：{{ userNameMap[r.reporter]||r.reporter }}<br/>
                  汇报接受人：{{ userNameMap[task.toReporter]||task.toReporter }}
                </div>
                <el-button v-if="!r.isRead&&r.toReporter===currentAccount" link type="danger" size="small" @click="handleMarkRead(r)">已读</el-button>
                <el-tag v-else-if="r.isRead" size="small" type="info">已读</el-tag>
              </div>
            </div>
          </el-card>
        </el-timeline-item>
      </el-timeline>
      <el-empty v-else description="暂无汇报记录" />
    </el-card>

    <!-- Report Dialog -->
    <el-dialog v-model="showReport" title="添加汇报" width="600px">
      <el-form ref="reportFormRef" :model="reportForm" label-width="100px">
        <el-form-item label="汇报内容" prop="reportDesc" :rules="[{required:true,message:'请输入汇报内容'}]">
          <el-input v-model="reportForm.reportDesc" type="textarea" :rows="4" />
        </el-form-item>
        <el-form-item label="进度" prop="reportProcess">
          <el-input v-model="reportForm.reportProcess" placeholder="如：50%" />
        </el-form-item>
        <el-form-item label="是否完成">
          <el-switch v-model="reportForm.isComplete" active-text="已完成" inactive-text="进行中" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showReport=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleReport">提交汇报</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "TaskDetail" });
import { ref, reactive, onMounted, computed } from "vue";
import { ElMessage, type FormInstance } from "element-plus";
import { useRoute, useRouter } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import AttachmentPanel from "@/components/AttachmentPanel/index.vue";

const route = useRoute(); const router = useRouter();
const taskId = Number(route.query.id);
const loading=ref(false); const task=ref<any>({});
const reports=ref<any[]>([]);
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";

const canAccept = computed(()=>!task.value.receivedDate);

const colDateFields=new Set(['senderDate','receivedDate','lastReportDate','setStartDate','setCompleteDate','realyCompleteDate','createDate']);
const editFields=ref<any[]>([]);
const dicMap=reactive<{taskClass:Record<string,string>,taskLevel:Record<string,string>,state:Record<string,string>}>({taskClass:{},taskLevel:{},state:{}});
const userNameMap=ref<Record<string,string>>({});

async function loadDic(){
  const [clsR,lvR,stR,usrR]=await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=任务类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=任务状态"),
    http.get<any>("/api/AUSR?pageSize=9999")
  ]);
  if(clsR.code===200){const m:Record<string,string>={};clsR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.taskClass=m;}
  if(lvR.code===200){const m:Record<string,string>={};lvR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.taskLevel=m;}
  if(stR.code===200){const m:Record<string,string>={};stR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.state=m;}
  if(usrR.code===200){const m:Record<string,string>={};usrR.data.items.forEach((u:any)=>{m[u.account]=u.accountName||u.account});userNameMap.value=m;}
}

async function loadTask(){
  loading.value=true;
  try{
    const [taskR,colR,rptR]=await Promise.all([
      http.get<any>(`/api/PTASK/${taskId}`),
      http.get<any>("/api/PTASK/table-config"),
      http.get<any>(`/api/PTASK/${taskId}/reports`)
    ]);
    if(taskR.code===200) task.value=taskR.data||{};
    if(colR.code===200) editFields.value=(colR.data.columns||[]).filter((c:any)=>c.isVisable).sort((a:any,b:any)=>(a.displayIndex||0)-(b.displayIndex||0)).map((c:any)=>({...c,columnname:c.columnName,chname:c.chName}));
    if(rptR.code===200) reports.value=rptR.data.items||[];
  }finally{loading.value=false;}
}

async function handleAccept(){
  if(task.value.receiver!==currentAccount){ElMessage.warning("只有接受人本人才能接受该任务");return;}
  const r=await http.request<any>("put",`/api/PTASK/${taskId}/accept`);
  if(r.code===200){ElMessage.success("已接受任务");loadTask();}else ElMessage.error(r.message||"操作失败");
}
async function handleMarkRead(rpt:any){
  const r=await http.request<any>("put",`/api/PTASK/reports/${rpt.id}/read`);
  if(r.code===200){ElMessage.success("已标记已读");loadTask();}else ElMessage.error(r.message||"操作失败");
}
async function handleMarkAllRead(){
  const unread=reports.value.filter(r=>!r.isRead&&r.toReporter===currentAccount);
  if(!unread.length){ElMessage.info("没有需要标记已读的汇报");return;}
  for(const r of unread){await http.request<any>("put",`/api/PTASK/reports/${r.id}/read`);}
  ElMessage.success(`已标记 ${unread.length} 条已读`);loadTask();
}
async function handleCancelSend(){
  const r=await http.request<any>("put",`/api/PTASK/${taskId}`,{data:{...task.value,state:"PDM_TASKSTATE7"}});
  if(r.code===200){ElMessage.success("已取消派送");loadTask();}else ElMessage.error(r.message||"操作失败");
}

// Report
const showReport=ref(false); const submitLoading=ref(false);
const reportFormRef=ref<FormInstance>();
const reportForm=reactive({reportDesc:"",reportProcess:"",isComplete:false});
async function handleReport(){
  const ok=await reportFormRef.value?.validate().catch(()=>false); if(!ok)return;
  submitLoading.value=true;
  try{
    const r=await http.request<any>("post",`/api/PTASK/${taskId}/reports`,{data:{...reportForm}});
    if(r.code===200){ElMessage.success("汇报已提交");showReport.value=false;reportForm.reportDesc="";reportForm.reportProcess="";reportForm.isComplete=false;loadTask();}
    else ElMessage.error(r.message||"提交失败");
  }finally{submitLoading.value=false;}
}


onMounted(()=>{loadDic();loadTask();});
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mb-3{margin-bottom:12px}.mb-1{margin-bottom:4px}.ml-2{margin-left:8px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}.text-right{text-align:right}
.items-center{align-items:center}.items-start{align-items:flex-start}.gap-2{gap:8px}
.text-lg{font-size:18px}.text-base{font-size:16px}.text-sm{font-size:14px}.text-xs{font-size:12px}
.font-medium{font-weight:500}.text-gray-400{color:#9ca3af}.text-gray-600{color:#4b5563}
.flex-1{flex:1}
</style>
