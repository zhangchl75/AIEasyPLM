<script setup lang="ts">
defineOptions({ name: "Welcome" });
import { ref, reactive, computed, onMounted } from "vue";
import { storageLocal } from "@pureadmin/utils";
import { useRouter } from "vue-router";
import { http } from "@/utils/http";

const router = useRouter();
const userInfo = storageLocal().getItem<any>("user-info") || {};
const accountName = userInfo.nickname || userInfo.username || "用户";
const now = new Date();
const greeting = computed(() => {
  const h = now.getHours();
  if (h < 6) return "夜深了";
  if (h < 9) return "早上好";
  if (h < 12) return "上午好";
  if (h < 14) return "中午好";
  if (h < 18) return "下午好";
  return "晚上好";
});
const dateStr = `${now.getFullYear()}年${now.getMonth() + 1}月${now.getDate()}日`;

// 快捷菜单
const quickMenus = [
  { title: "产品库", icon: "i-ep-goods", path: "/product/library", color: "#409eff" },
  { title: "工作区", icon: "i-ep-monitor", path: "/product/workspace", color: "#67c23a" },
  { title: "项目列表", icon: "i-ep-list", path: "/project/list", color: "#e6a23c" },
  { title: "任务统计", icon: "i-ep-data-analysis", path: "/project/taskstats", color: "#f56c6c" },
  { title: "部门管理", icon: "i-ep-office-building", path: "/basicdata/dept", color: "#909399" },
  { title: "员工管理", icon: "i-ep-user", path: "/basicdata/employee", color: "#8e44ad" },
];

// 我的检出（模拟数据）
const checkouts = ref([
  { fileName: "发动机总成.SLDASM", checkoutTime: "2026-06-12 09:30", project: "X9 项目", user: accountName },
  { fileName: "曲轴零件图.SLDPRT", checkoutTime: "2026-06-11 15:20", project: "X9 项目", user: accountName },
  { fileName: "BOM明细表.xlsx", checkoutTime: "2026-06-10 08:45", project: "A3 改进", user: accountName },
]);

// 任务列表（真实数据，过滤当前用户相关）
const tasks=ref<any[]>([]);
const dicMap=reactive<{taskLevel:Record<string,string>,state:Record<string,string>}>({taskLevel:{},state:{}});
async function loadTasks(){
  const [taskR,lvR,stR]=await Promise.all([
    http.get<any>("/api/PTASK",{params:{page:1,pageSize:10}}),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=任务状态")
  ]);
  if(taskR.code===200) tasks.value=taskR.data.items||[];
  if(lvR.code===200){const m:Record<string,string>={};lvR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.taskLevel=m;}
  if(stR.code===200){const m:Record<string,string>={};stR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.state=m;}
}
function urgencyType(v:string){if(!v)return'info';if(v.includes('急'))return'danger';if(v.includes('高'))return'warning';if(v.includes('中'))return'primary';return'info';}
function stateType(v:string){if(!v)return'info';if(v.includes('STATE7'))return'info';if(v.includes('STATE5'))return'success';if(v.includes('STATE1'))return'danger';return'warning';}
function goTaskDetail(id:number){router.push({path:"/mywork/taskdetail",query:{id}});}

// 审批流
const activeWorkTab = ref("tasks");
const approvals = reactive<{needSign:any[],willSign:any[],currentUser:string}>({needSign:[],willSign:[],currentUser:""});
const allApprovals = computed(() => [
  ...approvals.needSign.map((a:any) => ({...a, _type:'needSign'})),
  ...approvals.willSign.map((a:any) => ({...a, _type:'willSign'})),
]);
async function loadApprovals(){
  try{
    const r = await http.get<any>("/api/AFLOW/my-approvals");
    console.log("my-approvals response:", r);
    if(r.code===200){
      approvals.currentUser = r.data.currentUser||"";
      approvals.needSign = r.data.needSign||[];
      approvals.willSign = r.data.willSign||[];
      console.log("currentUser:", r.data.currentUser, "needSign:", approvals.needSign.length, "willSign:", approvals.willSign.length, "needSign:", JSON.stringify(approvals.needSign), "willSign:", JSON.stringify(approvals.willSign));
    }
  }catch(e){console.error("loadApprovals error:", e); approvals.needSign=[];approvals.willSign=[];}
}
function goChangeDetail(objectId:any){
  router.push({path:"/change/engineering-detail",query:{id:objectId}});
}
onMounted(()=>{loadTasks();loadApprovals();});

// 更新的文档（模拟数据）
const updatedDocs = ref([
  { title: "X9项目设计说明书_V3.2.pdf", type: "PDF", updater: "张成龙", time: "2026-06-12 08:30" },
  { title: "传动系统BOM表_V2.xlsx", type: "Excel", updater: "顾建波", time: "2026-06-11 17:00" },
  { title: "曲轴工艺规范.docx", type: "Word", updater: "管理员", time: "2026-06-11 11:20" },
  { title: "发动机装配图.dwg", type: "CAD", updater: "张成龙", time: "2026-06-10 16:45" },
]);

function goMenu(path: string) {
  router.push(path);
}
</script>

<template>
  <div class="dashboard">
    <!-- 欢迎区 -->
    <el-card shadow="never" class="welcome-card mb-4">
      <div class="flex items-center justify-between">
        <div>
          <h2 class="text-2xl font-bold m-0">{{ greeting }}，{{ accountName }}</h2>
          <p class="text-gray-500 mt-2 mb-0">今天是 {{ dateStr }}，祝你工作愉快</p>
        </div>
        <div class="text-right text-gray-500 text-sm">
          <div>登录账号：{{ userInfo.username || "-" }}</div>
          <div>用户组：{{ userInfo.roles?.join("、") || "-" }}</div>
          <div>上次登录：{{ now.toLocaleString() }}</div>
        </div>
      </div>
    </el-card>

    <el-row :gutter="16">
      <!-- 左侧：任务列表 + 我的检出 -->
      <el-col :span="16">
        <!-- 任务列表（含审批流页签） -->
        <el-card shadow="never" class="mb-4">
          <el-tabs v-model="activeWorkTab">
            <el-tab-pane label="任务列表" name="tasks">
              <el-table :data="tasks" size="small" v-if="tasks.length">
                <el-table-column prop="taskDesc" label="任务描述" show-overflow-tooltip min-width="120" />
                <el-table-column label="紧急度" width="80">
                  <template #default="{row}">
                    <el-tag size="small" :type="urgencyType(dicMap.taskLevel[row.taskLevel]||row.taskLevel)">{{ dicMap.taskLevel[row.taskLevel]||row.taskLevel }}</el-tag>
                  </template>
                </el-table-column>
                <el-table-column label="完成日期" width="110">
                  <template #default="{row}">{{ row.setCompleteDate?.split('T')[0] }}</template>
                </el-table-column>
                <el-table-column label="任务状态" width="100">
                  <template #default="{row}">
                    <el-tag size="small" :type="stateType(row.state)">{{ dicMap.state[row.state]||row.state }}</el-tag>
                  </template>
                </el-table-column>
                <el-table-column width="70">
                  <template #default="{row}">
                    <el-button link type="primary" size="small" @click="goTaskDetail(row.id)">详情</el-button>
                  </template>
                </el-table-column>
              </el-table>
              <el-empty v-else description="暂无任务" />
            </el-tab-pane>
            <el-tab-pane name="approvals">
              <div v-if="approvals.currentUser" class="text-xs text-gray-400 mb-2">当前账号：{{ approvals.currentUser }}</div>
              <template #label>
                <span>审批流 <el-badge :value="approvals.needSign.length" :hidden="!approvals.needSign.length" class="ml-1" /></span>
              </template>
              <el-table :data="allApprovals" size="small" border v-if="allApprovals.length">
                <el-table-column prop="flowName" label="流程名称" min-width="120" show-overflow-tooltip />
                <el-table-column prop="flowDesc" label="流程描述" min-width="160" show-overflow-tooltip />
                <el-table-column prop="currentNodeName" label="当前节点" width="100" />
                <el-table-column label="状况" width="100">
                  <template #default="{row}">
                    <span v-if="row._type==='needSign'" class="text-red-500 font-medium">需要签署</span>
                    <span v-else class="text-gray-500">等待签署</span>
                  </template>
                </el-table-column>
                <el-table-column width="80">
                  <template #default="{row}">
                    <el-button link type="primary" size="small" @click="goChangeDetail(row.objectId)">查看</el-button>
                  </template>
                </el-table-column>
              </el-table>
              <el-empty v-else description="暂无审批" />
            </el-tab-pane>
          </el-tabs>
        </el-card>

        <!-- 我的检出 -->
        <el-card shadow="never">
          <template #header>
            <div class="flex items-center justify-between">
              <span class="text-base font-medium">我的检出</span>
              <el-tag size="small" type="warning">{{ checkouts.length }} 个文件</el-tag>
            </div>
          </template>
          <div v-for="(item, i) in checkouts" :key="i" class="checkout-item" :class="{ 'border-b pb-3 mb-3': i < checkouts.length - 1 }">
            <div class="flex items-center gap-2 mb-1">
              <el-icon color="#e6a23c"><i-ep-document /></el-icon>
              <span class="text-sm font-medium truncate">{{ item.fileName }}</span>
            </div>
            <div class="text-xs text-gray-500 ml-6">
              <span>{{ item.project }}</span>
              <el-divider direction="vertical" />
              <span>{{ item.checkoutTime }}</span>
            </div>
          </div>
        </el-card>
      </el-col>

      <!-- 右侧：更新文档 + 快捷菜单 -->
      <el-col :span="8">
        <!-- 更新的文档 -->
        <el-card shadow="never" class="mb-4">
          <template #header><span class="text-base font-medium">更新的文档</span></template>
          <el-table :data="updatedDocs" size="small" :show-header="false">
            <el-table-column width="100">
              <template #default="{ row }">
                <el-tag size="small" :type="row.type === 'CAD' ? '' : row.type === 'PDF' ? 'danger' : row.type === 'Excel' ? 'success' : 'primary'">{{ row.type }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="title" show-overflow-tooltip />
            <el-table-column prop="updater" width="80" />
            <el-table-column prop="time" width="150" />
          </el-table>
        </el-card>

        <!-- 快捷菜单 -->
        <el-card shadow="never">
          <template #header><span class="text-base font-medium">快捷菜单</span></template>
          <el-row :gutter="8">
            <el-col :span="8" v-for="m in quickMenus" :key="m.path" class="mb-3">
              <div class="quick-menu-item" @click="goMenu(m.path)">
                <div class="quick-icon" :style="{ backgroundColor: m.color }">
                  <el-icon color="#fff" :size="20"><component :is="m.icon" /></el-icon>
                </div>
                <span class="text-xs mt-1">{{ m.title }}</span>
              </div>
            </el-col>
          </el-row>
        </el-card>
      </el-col>
    </el-row>
  </div>
</template>

<style scoped>
.dashboard { padding: 16px; }
.mb-4 { margin-bottom: 16px; }
.mb-3 { margin-bottom: 12px; }
.mt-2 { margin-top: 8px; }
.mt-1 { margin-top: 4px; }
.m-0 { margin: 0; }
.ml-1 { margin-left: 4px; }
.ml-6 { margin-left: 24px; }
.text-2xl { font-size: 24px; }
.text-base { font-size: 16px; }
.text-sm { font-size: 14px; }
.text-xs { font-size: 12px; }
.text-gray-500 { color: #909399; }
.text-red-500 { color: #f56c6c; }
.text-right { text-align: right; }
.font-bold { font-weight: 700; }
.font-medium { font-weight: 500; }
.flex { display: flex; }
.items-center { align-items: center; }
.justify-between { justify-content: space-between; }
.gap-2 { gap: 8px; }
.truncate { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.border-b { border-bottom: 1px solid #ebeef5; }
.pb-3 { padding-bottom: 12px; }
.welcome-card {
  background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
  color: #fff;
  .text-gray-500 { color: rgba(255,255,255,.75); }
  h2 { color: #fff; }
}
.quick-menu-item {
  display: flex; flex-direction: column; align-items: center; cursor: pointer;
  padding: 8px 4px; border-radius: 8px; transition: background .2s;
  &:hover { background: #f5f7fa; }
}
.quick-icon {
  width: 44px; height: 44px; border-radius: 12px;
  display: flex; align-items: center; justify-content: center;
}
.checkout-item { }
</style>
