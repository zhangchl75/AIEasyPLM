<template>
  <div class="p-4" v-loading="pageLoading">
    <el-page-header @back="goBack" :title="pageTitle" class="mb-4" />

    <el-tabs v-model="activeTab" type="border-card" @tab-change="onTabChange">
      <!-- 基本信息 Tab -->
      <el-tab-pane label="基本信息" name="info">
        <el-card shadow="never">
          <template #header>
            <div class="flex justify-between items-center">
              <span class="text-base font-medium">项目信息</span>
              <div class="flex gap-2">
                <el-button type="primary" size="small" :disabled="proj.state!=='PDM_STATE1'" @click="showEditDialog=true">编辑</el-button>
              </div>
            </div>
          </template>
          <el-descriptions :column="2" border>
            <el-descriptions-item v-for="f in infoFields" :key="f.columnname" :label="f.chname" :span="f.columnname==='projectDesc'||f.columnname==='remark'?2:1">
              <el-tag v-if="f.columnname==='state'" size="small" :type="stateType(proj.state)">{{ stateName(proj.state) }}</el-tag>
              <el-tag v-else-if="f.columnname==='isColse'" :type="proj.isColse?'success':'info'" size="small">{{ proj.isColse?'已结项':'进行中' }}</el-tag>
              <el-tag v-else-if="f.columnname==='projectLevel'" size="small">{{ levelMap[proj.projectLevel]||proj.projectLevel||'-' }}</el-tag>
              <el-tag v-else-if="f.columnname==='projectRisk'" size="small">{{ riskMap[proj.projectRisk]||proj.projectRisk||'-' }}</el-tag>
              <span v-else-if="f.columnname==='projectClass'">{{ projectClassMap[proj.projectClass]||proj.projectClass||'-' }}</span>
              <span v-else-if="f.columnname==='projectSchedule'">{{ projectScheduleMap[proj.projectSchedule]||proj.projectSchedule||'-' }}</span>
              <span v-else-if="f.columnname==='projectPreson'||f.columnname==='creator'||f.columnname==='updator'">{{ userMap[proj[f.columnname]]||proj[f.columnname]||'-' }}</span>
              <span v-else-if="isInfoDateCol(f.columnname)&&proj[f.columnname]">{{ proj[f.columnname]?.split('T')[0] }}</span>
              <span v-else>{{ proj[f.columnname] ?? '' }}</span>
            </el-descriptions-item>
          </el-descriptions>
        </el-card>
      </el-tab-pane>

      <!-- 关联对象 Tab -->
      <el-tab-pane label="关联对象" name="objects" lazy>
        <el-card shadow="never">
          <template #header>
            <div class="flex justify-between items-center">
              <span class="text-base font-medium">项目关联对象</span>
              <div class="flex gap-2">
                <el-button type="primary" size="small" :disabled="proj.state!=='PDM_STATE1'" @click="showAddObjDialog=true">添加对象</el-button>
                <el-button type="danger" size="small" :disabled="proj.state!=='PDM_STATE1'||selectedObjs.length===0" @click="handleBatchRemoveObj">移除选中</el-button>
              </div>
            </div>
          </template>
          <el-table :data="objList" border stripe @selection-change="s=>selectedObjs=s" row-key="id">
            <el-table-column type="selection" width="45" />
            <el-table-column type="index" label="#" width="50" />
            <el-table-column prop="objectName" label="对象名称" min-width="160" show-overflow-tooltip />
            <el-table-column prop="objectCode" label="对象编码" min-width="120" />
            <el-table-column label="对象类型" width="100">
              <template #default="{ row }">
                <el-tag size="small" :type="row.objectClass==='PDMAT'?'warning':'primary'">{{ row.objectClass==='PDMAT'?'零部件':'文档' }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="objectVer" label="版本" width="80" />
            <el-table-column prop="objectDesc" label="对象说明" min-width="140" show-overflow-tooltip />
            <el-table-column prop="resultState" label="结果状态" width="100" />
            <el-table-column prop="creator" label="创建人" width="100">
              <template #default="{ row }">{{ userMap[row.creator]||row.creator||'-' }}</template>
            </el-table-column>
            <el-table-column prop="createDate" label="创建时间" width="140">
              <template #default="{ row }">{{ row.createDate?.split('T')[0] }}</template>
            </el-table-column>
            <el-table-column label="操作" width="140" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" size="small" :disabled="proj.state!=='PDM_STATE1'" @click="handleEditObj(row)">编辑</el-button>
                <el-button link type="danger" size="small" :disabled="proj.state!=='PDM_STATE1'" @click="handleRemoveObj(row)">移除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-tab-pane>

      <!-- 团队成员 Tab -->
      <el-tab-pane label="团队成员" name="team" lazy>
        <el-card shadow="never">
          <template #header>
            <div class="flex justify-between items-center">
              <span class="text-base font-medium">项目团队</span>
              <div class="flex gap-2">
                <el-button type="primary" size="small" :disabled="proj.state!=='PDM_STATE1'" @click="handleAddMember">添加成员</el-button>
              </div>
            </div>
          </template>
          <el-table :data="teamList" border stripe row-key="id">
            <el-table-column type="index" label="#" width="50" />
            <el-table-column prop="account" label="人员账号" width="140" />
            <el-table-column prop="accountName" label="人员姓名" width="120" />
            <el-table-column prop="projectRole" label="项目角色" width="140">
              <template #default="{ row }">{{ memberRoleMap[row.projectRole]||row.projectRole||'-' }}</template>
            </el-table-column>
            <el-table-column prop="creator" label="创建人" width="100">
              <template #default="{ row }">{{ userMap[row.creator]||row.creator||'-' }}</template>
            </el-table-column>
            <el-table-column prop="createDate" label="创建时间" width="140">
              <template #default="{ row }">{{ row.createDate?.split('T')[0] }}</template>
            </el-table-column>
            <el-table-column prop="remak" label="备注" min-width="140" show-overflow-tooltip />
            <el-table-column label="操作" width="140" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" size="small" :disabled="proj.state!=='PDM_STATE1'" @click="handleEditMember(row)">编辑</el-button>
                <el-button link type="danger" size="small" :disabled="proj.state!=='PDM_STATE1'" @click="handleRemoveMember(row)">移除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-tab-pane>

      <!-- 附件 Tab -->
      <el-tab-pane label="附件" name="attachments" lazy>
        <AttachmentPanel :ath-class="'PROJ'" :object-id="projId" :editable="proj.state==='PDM_STATE1'" />
      </el-tab-pane>

      <!-- 任务 Tab -->
      <el-tab-pane label="项目任务" name="tasks" lazy>
        <el-card shadow="never">
          <template #header>
            <div class="flex justify-between items-center">
              <span class="text-base font-medium">项目任务</span>
              <div class="flex gap-2">
                <el-button type="primary" size="small" @click="handleAddTask(null)">新增根任务</el-button>
                <el-button type="success" size="small" :disabled="!selectedTasks.length" @click="handleSendSelectedTasks">派送选中</el-button>
              </div>
            </div>
          </template>
          <el-table :data="taskTree" border stripe row-key="id" :tree-props="{ children: '_children', hasChildren: '_hasChildren' }"
            @selection-change="s=>selectedTasks=s" default-expand-all max-height="500">
            <el-table-column type="selection" width="40" />
            <el-table-column prop="wbs" label="WBS" width="80" />
            <el-table-column prop="taskName" label="任务名称" min-width="180" show-overflow-tooltip />
            <el-table-column label="任务类型" width="100">
              <template #default="{row:r}">{{ taskClassMap[r.taskClass]||r.taskClass||'-' }}</template>
            </el-table-column>
            <el-table-column prop="sender" label="派送人" width="100">
              <template #default="{row:r}">{{ userMap[r.sender]||r.sender||'-' }}</template>
            </el-table-column>
            <el-table-column prop="receiver" label="接收人" width="100">
              <template #default="{row:r}">{{ userMap[r.receiver]||r.receiver||'-' }}</template>
            </el-table-column>
            <el-table-column prop="manHour" label="工时" width="70" />
            <el-table-column prop="processDesc" label="进度" width="70" />
            <el-table-column label="计划开始" width="110">
              <template #default="{row:r}">{{ r.setStartDate?.split('T')[0]||'-' }}</template>
            </el-table-column>
            <el-table-column label="计划完成" width="110">
              <template #default="{row:r}">{{ r.setCompleteDate?.split('T')[0]||'-' }}</template>
            </el-table-column>
            <el-table-column prop="state" label="状态" width="80">
              <template #default="{row:r}">
                <el-tag size="small" :type="r.state==='PDM_TASKSTATE2'?'success':r.state==='PDM_TASKSTATE1'?'warning':'info'">
                  {{ taskStateMap[r.state]||r.state||'-' }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="180" fixed="right">
              <template #default="{row:r}">
                <el-button link type="primary" size="small" @click="handleAddTask(r)">子任务</el-button>
                <el-button link type="primary" size="small" :disabled="!!r.receivedDate||!!r.senderDate" @click="handleEditTask(r)">编辑</el-button>
                <el-button link type="danger" size="small" @click="handleDeleteTask(r)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-tab-pane>

      <!-- 甘特图 Tab -->
      <el-tab-pane label="甘特图" name="gantt" lazy>
        <GanttChart :tasks="allTasks" v-if="allTasks.length" />
        <el-empty v-else description="暂无任务数据" />
      </el-tab-pane>

      <!-- 审批流程 Tab（共用 ApprovalFlowPanel 组件） -->
      <el-tab-pane label="审批流程" name="flow" lazy>
        <ApprovalFlowPanel ref="flowPanelRef" :api-prefix="'/api/PROJ'" :object-id="projId"
          :editable="proj.state==='PDM_STATE1'||proj.state==='PDM_STATE2'"
          :user-map="userMap" :current-account="currentAccount" @refreshed="onFlowRefreshed" />
      </el-tab-pane>
    </el-tabs>

    <!-- 编辑项目信息 Dialog -->
    <el-dialog v-model="showEditDialog" title="编辑项目信息" width="650px" @open="loadInfoEditFields" @close="editFormRef?.resetFields()">
      <el-form ref="editFormRef" :model="editForm" label-width="110px">
        <template v-for="f in infoEditFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="infoEditRules(f)">
            <el-select v-if="f.columnname==='projectLevel'" v-model="editForm.projectLevel" clearable style="width:100%">
              <el-option v-for="d in dicLevel" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectRisk'" v-model="editForm.projectRisk" clearable style="width:100%">
              <el-option v-for="d in dicLevel" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectClass'" v-model="editForm.projectClass" clearable style="width:100%">
              <el-option v-for="d in dicProjectClass" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectSchedule'" v-model="editForm.projectSchedule" clearable style="width:100%">
              <el-option v-for="d in dicProjectSchedule" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='projectPreson'" v-model="editForm.projectPreson" clearable filterable style="width:100%">
              <el-option v-for="u in userList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-switch v-else-if="f.columnname==='isColse'" v-model="editForm.isColse" active-text="已结项" inactive-text="进行中" />
            <el-date-picker v-else-if="isInfoDateCol(f.columnname)" v-model="editForm[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" />
            <el-input v-else v-model="editForm[f.columnname]" :type="f.columnname==='projectCost'||f.columnname==='manHour'?'number':'text'" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="showEditDialog=false">取消</el-button>
        <el-button type="primary" :loading="editSubmitting" @click="handleSaveInfo">保存</el-button>
      </template>
    </el-dialog>

    <!-- 添加关联对象（共用 SelectObjectDialog） -->
    <SelectObjectDialog v-model:visible="showAddObjDialog" :exclude-object-ids="existingObjectIds" @confirm="onAddObjConfirm" />

    <!-- 编辑关联对象 Dialog -->
    <el-dialog v-model="showEditObjDialog" title="编辑关联对象" width="500px">
      <el-form ref="editObjFormRef" :model="editObjForm" label-width="100px">
        <el-form-item label="对象说明">
          <el-input v-model="editObjForm.objectDesc" />
        </el-form-item>
        <el-form-item label="结果状态">
          <el-input v-model="editObjForm.resultState" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="editObjForm.remark" type="textarea" :rows="2" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showEditObjDialog=false">取消</el-button>
        <el-button type="primary" :loading="editObjSubmitting" @click="handleSaveObj">保存</el-button>
      </template>
    </el-dialog>

    <!-- 团队成员 Dialog -->
    <el-dialog v-model="showAddMemberDialog" :title="editingMember?'修改团队成员':'添加团队成员'" width="500px">
      <el-form ref="memberFormRef" :model="memberForm" label-width="100px">
        <el-form-item label="人员" prop="account" :rules="[{required:true,message:'请选择人员'}]">
          <el-select v-model="memberForm.account" clearable filterable style="width:100%" :disabled="!!editingMember">
            <el-option v-for="u in userList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
          </el-select>
        </el-form-item>
        <el-form-item label="项目角色" prop="projectRole">
          <el-select v-model="memberForm.projectRole" clearable filterable style="width:100%">
            <el-option v-for="d in dicMember" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
          </el-select>
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="memberForm.remak" type="textarea" :rows="2" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showAddMemberDialog=false">取消</el-button>
        <el-button type="primary" :loading="memberSubmitting" @click="handleSaveMember">保存</el-button>
      </template>
    </el-dialog>

    <!-- 任务编辑 Dialog -->
    <el-dialog v-model="taskDialogVisible" :title="editingTask?'编辑任务':'新增任务'" width="600px">
      <el-form ref="taskFormRef" :model="taskForm" label-width="100px">
        <el-form-item label="任务名称" prop="TaskName" :rules="[{required:true,message:'请输入任务名称'}]">
          <el-input v-model="taskForm.TaskName" />
        </el-form-item>
        <el-form-item label="任务描述">
          <el-input v-model="taskForm.TaskDesc" type="textarea" :rows="2" />
        </el-form-item>
        <el-form-item label="接收人">
          <el-select v-model="taskForm.Receiver" clearable filterable style="width:100%">
            <el-option v-for="u in teamList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
          </el-select>
        </el-form-item>
        <el-form-item label="前置任务">
          <el-select v-model="taskForm.BeforeTask" clearable style="width:100%">
            <el-option v-for="t in allTasks" :key="t.id" :label="(t.wbs||'')+' '+t.taskName" :value="t.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="工时">
          <el-input v-model="taskForm.ManHour" type="number" />
        </el-form-item>
        <el-form-item label="计划开始">
          <el-date-picker v-model="taskForm.SetStartDate" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" />
        </el-form-item>
        <el-form-item label="计划完成">
          <el-date-picker v-model="taskForm.SetCompleteDate" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" />
        </el-form-item>
        <el-form-item label="里程碑">
          <el-input v-model="taskForm.Milestone" placeholder="里程碑标识" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="taskForm.Remark" type="textarea" :rows="2" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="taskDialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="taskSubmitting" @click="handleSaveTask">确定</el-button>
      </template>
    </el-dialog>

  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProjectDetail" });
import { ref, reactive, computed, onMounted, watch, nextTick } from "vue";
import { useRouter, useRoute } from "vue-router";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import { storageLocal } from "@pureadmin/utils";
import AttachmentPanel from "@/components/AttachmentPanel/index.vue";
import SelectObjectDialog from "@/components/SelectObjectDialog/index.vue";
import ApprovalFlowPanel from "@/components/ApprovalFlowPanel/index.vue";
import GanttChart from "@/components/GanttChart/index.vue";
import {
  getById, update, getObjects, addObject, updateObject, removeObject,
  getTeam, addTeamMember, updateTeamMember, removeTeamMember,
  getTasks, createTask, updateTask, deleteTask, sendTask,
  type ProjDto, type ProjObjDto, type ProjTeamDto, type TaskDto
} from "@/api/proj";

const router = useRouter();
const route = useRoute();
const projId = computed(() => Number(route.query.id) || 0);

const pageLoading = ref(false);
const activeTab = ref("info");
const proj = reactive<ProjDto>({ id: 0 });
const pageTitle = computed(() => proj.projectName ? `项目详情 - ${proj.projectName}` : '项目详情');
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";

function goBack() { router.push({ name: "ProjectList" }); }

// ============ 字典 ============
const dicProjectClass = ref<any[]>([]);
const dicState = ref<any[]>([]);
const dicLevel = ref<any[]>([]);
const dicProjectSchedule = ref<any[]>([]);
const dicMember = ref<any[]>([]);
const userList = ref<any[]>([]);

const levelMap = computed(() => { const m: Record<string,string> = {}; dicLevel.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const riskMap = computed(() => { const m: Record<string,string> = {}; dicLevel.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const projectClassMap = computed(() => { const m: Record<string,string> = {}; dicProjectClass.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const projectScheduleMap = computed(() => { const m: Record<string,string> = {}; dicProjectSchedule.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const memberRoleMap = computed(() => { const m: Record<string,string> = {}; dicMember.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const userMap = computed(() => { const m: Record<string,string> = {}; userList.value.forEach((u: any) => m[u.account] = u.accountName || u.account); return m; });
async function loadDic() {
  const [r1, r2, r3, r4, r5, r6] = await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=项目类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=生命周期状态"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=项目进度状态"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=项目角色"),
    http.get<any>("/api/AUSR?pageSize=9999"),
  ]);
  if (r1.code === 200) dicProjectClass.value = r1.data.items || [];
  if (r2.code === 200) dicState.value = r2.data.items || [];
  if (r3.code === 200) dicLevel.value = r3.data.items || [];
  if (r4.code === 200) dicProjectSchedule.value = r4.data.items || [];
  if (r5.code === 200) dicMember.value = r5.data.items || [];
  if (r6.code === 200) userList.value = r6.data.items || [];
}

const dateFields = new Set(["planStartDate", "planCompleteDate", "realyCompleteDate", "createDate", "updateDate"]);
function isInfoDateCol(name: string) { return dateFields.has(name); }

function stateType(s?: string) {
  if (s === 'PDM_STATE1') return 'info';
  if (s === 'PDM_STATE2' || s === 'PDM_STATE3') return 'warning';
  if (s === 'PDM_STATE4') return 'success';
  return '';
}
function stateName(s?: string) {
  const found = dicState.value.find((d: any) => d.dicCode === s);
  return found?.dicName || s || '-';
}

// ============ 基本信息 ============
const infoFields = ref<any[]>([]);
const tableConfigAll = ref<any[]>([]);

async function loadProjectInfo() {
  pageLoading.value = true;
  try {
    const res = await getById(projId.value);
    if (res.code === 200) {
      Object.assign(proj, toCamelKeys(res.data));
    }
    try {
      const tr = await http.get<any>("/api/PROJ/table-config");
      if (tr.code === 200) {
        const raw = Array.isArray(tr.data) ? tr.data : (tr.data?.columns || []);
        tableConfigAll.value = raw.map((c: any) => ({
          ...c, columnname: camelName(c.columnname || c.columnName || c.ColumnName || ''), chname: c.chname
        }));
        infoFields.value = tableConfigAll.value
          .filter((c: any) => c.isvisable && c.columnname !== 'id')
          .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0));
      }
    } catch { /* ignore */ }
  } catch { ElMessage.error("加载项目信息失败"); }
  finally { pageLoading.value = false; }
}

// Edit info
const showEditDialog = ref(false);
const editFormRef = ref<FormInstance>();
const editSubmitting = ref(false);
const infoEditFields = ref<any[]>([]);
const editForm = reactive<any>({});

function loadInfoEditFields() {
  Object.assign(editForm, toCamelKeys(proj));
  infoEditFields.value = tableConfigAll.value.filter((c: any) => {
    const cn = c.columnname.toLowerCase();
    return cn !== 'id' && cn !== 'creator' && cn !== 'createdate' && cn !== 'updator'
      && cn !== 'updatedate' && cn !== 'fromobject' && cn !== 'fromid' && cn !== 'flowcode' && cn !== 'state'
      && !(c.isreadonly);
  }).map((c: any) => ({
    ...c, columnname: camelName(c.columnname||''), chname: c.chname
  }));
}

function infoEditRules(f: any) {
  return f.isnotnull || f.isNotNull ? [{ required: true, message: f.chname + "不能为空", trigger: "blur" }] : [];
}

async function handleSaveInfo() {
  const ok = await editFormRef.value?.validate().catch(() => false); if (!ok) return;
  editSubmitting.value = true;
  try {
    const payload: any = {};
    for (const k of Object.keys(editForm)) {
      if (editForm[k] !== undefined && editForm[k] !== (proj as any)[k]) {
        payload[k[0].toUpperCase() + k.slice(1)] = editForm[k];
      }
    }
    if (Object.keys(payload).length === 0) { showEditDialog.value = false; editSubmitting.value = false; return; }
    const res = await update(projId.value, payload);
    if (res.code === 200) { ElMessage.success("保存成功"); showEditDialog.value = false; loadProjectInfo(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { editSubmitting.value = false; }
}

// ============ 关联对象 ============
const objList = ref<ProjObjDto[]>([]);
const selectedObjs = ref<ProjObjDto[]>([]);
const existingObjectIds = computed(() => objList.value.map(o => String(o.objectId)).filter(Boolean));

async function loadObjects() {
  try {
    const res = await getObjects(projId.value);
    if (res.code === 200) { objList.value = (res.data.items || []).map(toCamelKeys); }
  } catch { /* ignore */ }
}

// 共用 SelectObjectDialog
const showAddObjDialog = ref(false);

function onAddObjConfirm(rows: any[]) {
  if (!rows.length) return;
  const added: string[] = [];
  const failed: string[] = [];
  Promise.all(rows.map(async (obj) => {
    const cls = obj.objectClass || (obj.iCode ? 'PDMAT' : 'PDDFL');
    try {
      const res = await addObject(projId.value, {
        ObjectClass: cls, ObjectId: String(obj.objectId || obj.id),
        ObjectVer: obj.objectVersion || obj.lastVersion || 'A1.0'
      });
      if (res.code === 200) added.push(obj.objectName || obj.fileName || obj.iName || '');
      else failed.push(obj.objectName || obj.fileName || obj.iName || '');
    } catch { failed.push(obj.objectName || obj.fileName || obj.iName || ''); }
  })).then(() => {
    if (added.length) ElMessage.success(`成功添加 ${added.length} 个对象`);
    if (failed.length) ElMessage.warning(`${failed.length} 个对象添加失败`);
    loadObjects();
  });
}

// Edit object
const showEditObjDialog = ref(false);
const editObjFormRef = ref<FormInstance>();
const editObjForm = reactive({ objectDesc: "", resultState: "", remark: "" });
const editingObjId = ref(0);
const editObjSubmitting = ref(false);

function handleEditObj(row: ProjObjDto) {
  editingObjId.value = row.id;
  editObjForm.objectDesc = row.objectDesc || "";
  editObjForm.resultState = row.resultState || "";
  editObjForm.remark = row.remark || "";
  showEditObjDialog.value = true;
}

async function handleSaveObj() {
  editObjSubmitting.value = true;
  try {
    const payload: any = {};
    if (editObjForm.objectDesc) payload.ObjectDesc = editObjForm.objectDesc;
    if (editObjForm.resultState) payload.ResultState = editObjForm.resultState;
    if (editObjForm.remark) payload.Remark = editObjForm.remark;
    const res = await updateObject(projId.value, editingObjId.value, payload);
    if (res.code === 200) { ElMessage.success("保存成功"); showEditObjDialog.value = false; loadObjects(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { editObjSubmitting.value = false; }
}

async function handleRemoveObj(row: ProjObjDto) {
  await ElMessageBox.confirm("确定移除该关联对象?", "确认", { type: "warning" });
  const res = await removeObject(projId.value, row.id);
  if (res.code === 200) { ElMessage.success("移除成功"); loadObjects(); }
  else ElMessage.error(res.message);
}

async function handleBatchRemoveObj() {
  if (!selectedObjs.value.length) return;
  await ElMessageBox.confirm(`确定移除 ${selectedObjs.value.length} 个关联对象?`, "确认", { type: "warning" });
  let fail = 0;
  for (const o of selectedObjs.value) {
    const res = await removeObject(projId.value, o.id);
    if (res.code !== 200) fail++;
  }
  ElMessage.success(`移除完成${fail>0?`，${fail}条失败`:''}`);
  selectedObjs.value = [];
  loadObjects();
}

// ============ 团队成员 ============
const teamList = ref<ProjTeamDto[]>([]);

async function loadTeam() {
  try {
    const res = await getTeam(projId.value);
    if (res.code === 200) { teamList.value = (res.data.items || []).map(toCamelKeys); }
  } catch { /* ignore */ }
}

const showAddMemberDialog = ref(false);
const memberFormRef = ref<FormInstance>();
const memberForm = reactive({ account: "", projectRole: "", remak: "" });
const editingMember = ref<any>(null);
const memberSubmitting = ref(false);

function handleAddMember() {
  editingMember.value = null;
  memberForm.account = "";
  memberForm.projectRole = "";
  memberForm.remak = "";
  showAddMemberDialog.value = true;
}

function handleEditMember(row: ProjTeamDto) {
  editingMember.value = row;
  memberForm.account = row.account || "";
  memberForm.projectRole = row.projectRole || "";
  memberForm.remak = row.remak || "";
  showAddMemberDialog.value = true;
}

async function handleSaveMember() {
  const ok = await memberFormRef.value?.validate().catch(() => false); if (!ok) return;
  memberSubmitting.value = true;
  try {
    if (editingMember.value) {
      const payload: any = {};
      if (memberForm.projectRole) payload.ProjectRole = memberForm.projectRole;
      if (memberForm.remak) payload.Remak = memberForm.remak;
      payload.Account = memberForm.account;
      const res = await updateTeamMember(projId.value, editingMember.value.id, payload);
      if (res.code === 200) { ElMessage.success("修改成功"); showAddMemberDialog.value = false; loadTeam(); }
      else ElMessage.error(res.message);
    } else {
      const res = await addTeamMember(projId.value, {
        Account: memberForm.account,
        ProjectRole: memberForm.projectRole,
        Remak: memberForm.remak
      });
      if (res.code === 200) { ElMessage.success("添加成功"); showAddMemberDialog.value = false; loadTeam(); }
      else ElMessage.error(res.message);
    }
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { memberSubmitting.value = false; }
}

async function handleRemoveMember(row: ProjTeamDto) {
  await ElMessageBox.confirm("确定移除该团队成员?", "确认", { type: "warning" });
  const res = await removeTeamMember(projId.value, row.id);
  if (res.code === 200) { ElMessage.success("移除成功"); loadTeam(); }
  else ElMessage.error(res.message);
}

// ============ 任务管理 ============
const allTasks = ref<TaskDto[]>([]);
const selectedTasks = ref<any[]>([]);
const taskClassMap: Record<string,string> = { 'PDM_TASKNEME7':'计划任务', 'PDM_TASKNEME2':'流程任务' };
const taskStateMap: Record<string,string> = { 'PDM_TASKSTATE1':'待派送', 'PDM_TASKSTATE2':'已接收', 'PDM_TASKSTATE3':'进行中', 'PDM_TASKSTATE4':'已完成' };

// 构建树形结构
const taskTree = computed(() => {
  const list = allTasks.value.map(t => ({ ...t, _children: [] as any[] }));
  const map = new Map<number, any>();
  list.forEach(t => map.set(t.id, t));
  const roots: any[] = [];
  list.forEach(t => {
    if (t.pId && map.has(t.pId)) {
      map.get(t.pId)!._children.push(t);
    } else {
      roots.push(t);
    }
  });
  list.forEach(t => { if (t._children.length === 0) delete (t as any)._children; else (t as any)._hasChildren = true; });
  return roots;
});

async function loadTasks() {
  try {
    const res = await getTasks(projId.value);
    if (res.code === 200) { allTasks.value = (res.data.items || []).map(toCamelKeys); }
  } catch { allTasks.value = []; }
}

const taskDialogVisible = ref(false);
const taskFormRef = ref<FormInstance>();
const taskSubmitting = ref(false);
const editingTask = ref<any>(null);
const parentTask = ref<any>(null);
const taskForm = reactive<any>({
  TaskName: "", TaskDesc: "", Receiver: "", BeforeTask: null,
  ManHour: null, SetStartDate: null, SetCompleteDate: null, Milestone: "", Remark: ""
});

function handleAddTask(parent: any) {
  parentTask.value = parent;
  editingTask.value = null;
  Object.keys(taskForm).forEach(k => (taskForm as any)[k] = (k === 'TaskName' || k === 'TaskDesc') ? '' : (k === 'BeforeTask' ? null : (k === 'ManHour' ? null : (k.includes('Date') ? null : ''))));
  taskDialogVisible.value = true;
}

function handleEditTask(task: any) {
  editingTask.value = task;
  parentTask.value = null;
  taskForm.TaskName = task.taskName || "";
  taskForm.TaskDesc = task.taskDesc || "";
  taskForm.Receiver = task.receiver || "";
  taskForm.BeforeTask = task.beforeTask || null;
  taskForm.ManHour = task.manHour || null;
  taskForm.SetStartDate = task.setStartDate || null;
  taskForm.SetCompleteDate = task.setCompleteDate || null;
  taskForm.Milestone = task.milestone || "";
  taskForm.Remark = task.remark || "";
  taskDialogVisible.value = true;
}

async function handleSaveTask() {
  const ok = await taskFormRef.value?.validate().catch(() => false); if (!ok) return;
  taskSubmitting.value = true;
  try {
    const payload: any = {
      TaskName: taskForm.TaskName, TaskDesc: taskForm.TaskDesc,
      Receiver: taskForm.Receiver, BeforeTask: taskForm.BeforeTask || undefined,
      ManHour: taskForm.ManHour, SetStartDate: taskForm.SetStartDate || undefined,
      SetCompleteDate: taskForm.SetCompleteDate || undefined, Milestone: taskForm.Milestone, Remark: taskForm.Remark
    };
    if (parentTask.value) payload.PId = parentTask.value.id;

    if (editingTask.value) {
      const res = await updateTask(projId.value, editingTask.value.id, payload);
      if (res.code === 200) { ElMessage.success("修改成功"); taskDialogVisible.value = false; loadTasks(); }
      else ElMessage.error(res.message);
    } else {
      if (!parentTask.value) payload.PId = 0;
      const res = await createTask(projId.value, payload);
      if (res.code === 200) { ElMessage.success("新增成功"); taskDialogVisible.value = false; loadTasks(); }
      else ElMessage.error(res.message);
    }
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { taskSubmitting.value = false; }
}

async function handleDeleteTask(task: any) {
  await ElMessageBox.confirm("确定删除该任务? 子任务也将被删除。", "确认", { type: "warning" });
  const res = await deleteTask(projId.value, task.id);
  if (res.code === 200) { ElMessage.success("删除成功"); loadTasks(); }
  else ElMessage.error(res.message);
}

async function handleSendSelectedTasks() {
  if (!selectedTasks.value.length) return;
  await ElMessageBox.confirm(`确定派送 ${selectedTasks.value.length} 个任务?`, "确认", { type: "info" });
  let ok = 0, fail = 0;
  for (const t of selectedTasks.value) {
    try {
      const res = await sendTask(projId.value, t.id);
      if (res.code === 200) ok++; else fail++;
    } catch { fail++; }
  }
  ElMessage.success(`派送完成：${ok} 成功${fail > 0 ? `，${fail} 失败` : ''}`);
  selectedTasks.value = [];
  loadTasks();
}

// ============ 审批流程（共用 ApprovalFlowPanel 组件） ============
const flowPanelRef = ref<InstanceType<typeof ApprovalFlowPanel>>();

function onFlowRefreshed() { loadProjectInfo(); }

// Tab switch
function onTabChange(tab: string) {
  if (tab === 'objects') loadObjects();
  else if (tab === 'team') loadTeam();
  else if (tab === 'tasks') { loadTasks(); loadTeam(); }
  else if (tab === 'gantt') loadTasks();
  else if (tab === 'flow') flowPanelRef.value?.loadFlow();
}

watch(projId, (val) => { if (val) loadProjectInfo(); }, { immediate: true });
onMounted(() => { loadDic(); });
</script>

<style scoped>
.p-4{padding:16px}.mb-2{margin-bottom:8px}.mb-3{margin-bottom:12px}.mb-4{margin-bottom:16px}.mt-1{margin-top:4px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-center{text-align:center}.py-4{padding-top:16px;padding-bottom:16px}
.text-base{font-size:15px}.font-medium{font-weight:500}.text-gray-400{color:#9ca3af}
</style>
