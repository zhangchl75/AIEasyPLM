<template>
  <div class="p-4">
    <!-- 顶部标题栏（仅显示基本信息，编辑和删除按钮移到变更信息页签内） -->
    <el-card shadow="never" class="mb-4">
      <div class="flex justify-between items-center">
        <div class="flex items-center gap-2">
          <el-button size="small" @click="goBack">← 返回</el-button>
          <el-divider direction="vertical" />
          <span class="text-lg font-medium">变更单详情：{{ detail.changeName || detail.changeCode || '-' }}</span>
          <el-tag :type="stateType(detail.state)" size="small">{{ stateMap[detail.state]||detail.state||'-' }}</el-tag>
        </div>
      </div>
    </el-card>

    <!-- Tab 内容区 -->
    <el-tabs v-model="activeTab" class="detail-tabs">
      <!-- 变更信息 -->
      <el-tab-pane label="变更信息" name="info">
        <el-card shadow="never">
          <div class="mb-2 flex gap-2">
            <el-button type="warning" size="small" @click="handleEdit" :disabled="detail.state!=='PDM_STATE1'&&detail.state!=='PDM_STATE2'">编辑</el-button>
          </div>
          <el-descriptions :column="3" border size="small">
            <el-descriptions-item v-for="f in detailFields" :key="f.columnname" :label="f.chname"
              :span="f.columnname==='remark'||f.columnname==='changeDesc'?3:1">
              <el-tag v-if="f.columnname==='state'" :type="stateType(detail[f.columnname])" size="small">
                {{ stateMap[detail[f.columnname]]||detail[f.columnname]||'-' }}
              </el-tag>
              <el-tag v-else-if="f.columnname==='isComplete'" :type="detail.isComplete?'success':'info'" size="small">
                {{ detail.isComplete?'已完成':'进行中' }}
              </el-tag>
              <span v-else-if="f.columnname==='changeType'">{{ dicChangeTypeMap[detail.changeType]||detail.changeType||'-' }}</span>
              <span v-else-if="f.columnname==='changeCauseType'">{{ dicChangeCauseMap[detail.changeCauseType]||detail.changeCauseType||'-' }}</span>
              <span v-else-if="f.columnname==='changeLevel'">{{ dicChangeLevelMap[detail.changeLevel]||detail.changeLevel||'-' }}</span>
              <span v-else-if="f.columnname==='changePerson'||f.columnname==='dutyPerson'||f.columnname==='creator'">
                {{ ausrMap[detail[f.columnname]]||detail[f.columnname]||'-' }}
              </span>
              <span v-else-if="isDateCol(f.columnname)&&detail[f.columnname]">{{ detail[f.columnname]?.split('T')[0] }}</span>
              <span v-else>{{ detail[f.columnname] ?? '-' }}</span>
            </el-descriptions-item>
          </el-descriptions>
        </el-card>
      </el-tab-pane>

      <!-- 关联对象（绑定 CHNGOBJVIEW 视图，ACLN驱动） -->
      <el-tab-pane label="关联对象" name="objects">
        <el-card shadow="never">
          <div class="mb-2 flex gap-2">
            <el-button type="primary" size="small" @click="handleAddObj">添加对象</el-button>
            <el-dropdown trigger="click" @command="handleCollect">
              <el-button type="warning" size="small">收集对象 ▾</el-button>
              <template #dropdown>
                <el-dropdown-menu>
                  <el-dropdown-item command="doc">按文档结构</el-dropdown-item>
                  <el-dropdown-item command="part">按产品结构</el-dropdown-item>
                  <el-dropdown-item command="related">按关联对象</el-dropdown-item>
                </el-dropdown-menu>
              </template>
            </el-dropdown>
            <el-button type="danger" size="small" :disabled="selectedObjRows.length===0" @click="handleBatchDeleteObj">批量删除</el-button>
          </div>
          <el-table :data="viewObjects" border stripe size="small" max-height="500" @selection-change="s=>selectedObjRows=s">
            <el-table-column type="selection" width="40" />
            <el-table-column type="index" label="#" width="40" />
            <el-table-column v-for="col in viewColumns" :key="col.columnname" :prop="col.columnname"
              :label="col.chname" :min-width="col.colwidth||100" show-overflow-tooltip>
              <template #default="{ row }">
                <el-tag v-if="col.columnname==='objectClass'" size="small" :type="row.objectClass==='PDDFL'?'primary':row.objectClass==='PDMAT'?'warning':'info'">
                  {{ row.objectClass==='PDDFL'?'文档':row.objectClass==='PDMAT'?'零部件':row.objectClass||'-' }}
                </el-tag>
                <el-tag v-else-if="col.columnname==='checkoutStatus'" size="small" :type="row.checkoutStatus?'warning':'success'">
                  {{ row.checkoutStatus?'检出':'检入' }}
                </el-tag>
                <el-tag v-else-if="col.columnname==='state'" size="small" type="info">
                  {{ lifecycleStateMap[row.state]||row.state||'-' }}
                </el-tag>
                <span v-else-if="col.columnname==='resultState'">{{ lifecycleStateMap[row.resultState]||row.resultState||'-' }}</span>
                <span v-else-if="col.columnname==='creator'||col.columnname==='owner'||col.columnname==='updator'">
                  {{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}
                </span>
                <span v-else-if="isViewDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
                <span v-else>{{ row[col.columnname] ?? '' }}</span>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="120" fixed="right">
              <template #default="{ row }">
                <el-button link type="primary" size="small" @click="handleEditObj(row)">编辑</el-button>
                <el-button link type="danger" size="small" @click="handleDeleteObj(row)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-tab-pane>

      <!-- 审批流 -->
      <el-tab-pane label="审批流" name="flow" lazy>
        <el-card shadow="never">
          <!-- 无流程 -->
          <div v-if="!flowData.flow" class="text-center py-4">
            <p class="text-gray-400 mb-4">暂无审批流程</p>
            <el-button type="primary" @click="showTemplateDialog=true" :disabled="detail.state!=='PDM_STATE1'&&detail.state!=='PDM_STATE2'">选择流程模板</el-button>
          </div>
          <template v-else>
            <!-- 右上角按钮 -->
            <div class="flex justify-end mb-2 gap-2">
              <el-button type="primary" size="small" @click="handleSubmitFlow" :disabled="!canSubmitFlow">提交流程</el-button>
              <el-button type="danger" size="small" @click="handleDeleteFlow" :disabled="!canDeleteFlow">删除流程</el-button>
            </div>
            <!-- 流程信息 -->
            <el-descriptions :column="3" border size="small" class="mb-3">
              <el-descriptions-item label="流程名称">{{ flowData.flow.flowName || '-' }}</el-descriptions-item>
              <el-descriptions-item label="流程编码">{{ flowData.flow.flowCode || '-' }}</el-descriptions-item>
              <el-descriptions-item label="状态">{{ flowStateMap[flowData.flow.flowState] || flowData.flow.flowState || '-' }}</el-descriptions-item>
            </el-descriptions>
            <!-- 节点列表 -->
            <div class="text-base font-medium mb-2">审批节点</div>
            <el-table :data="flowData.nodes" border stripe size="small">
              <el-table-column prop="fNodeNo" label="序号" width="50" />
              <el-table-column prop="fNodeName" label="节点名称" width="110" />
              <el-table-column label="签署人" width="100">
                <template #default="{row:r}">{{ ausrMap[r.checker]||r.checker||'-' }}</template>
              </el-table-column>
              <el-table-column label="实际签署人" width="100">
                <template #default="{row:r}">{{ ausrMap[r.realyChecker]||r.realyChecker||'-' }}</template>
              </el-table-column>
              <el-table-column prop="checkerResult" label="结果" width="70" />
              <el-table-column prop="checkerDesc" label="意见" min-width="120" show-overflow-tooltip />
              <el-table-column label="节点状态" width="90">
                <template #default="{row:r}">
                  <el-tag size="small" :type="r.fNodeState==='PDM_FLOWNODESTATE2'?'success':'info'">
                    {{ r.fNodeState==='PDM_FLOWNODESTATE2'?'已签署':'待签署' }}
                  </el-tag>
                </template>
              </el-table-column>
              <el-table-column prop="checkDate" label="签署时间" width="100">
                <template #default="{row:r}">{{ r.checkDate?.split('T')[0]||'-' }}</template>
              </el-table-column>
              <el-table-column label="操作" width="230" fixed="right">
                <template #default="{row:r}">
                  <el-button link type="info" size="small" @click="showNodeProps(r)">属性</el-button>
                  <!-- 已签署 + 当前账号是实际签署人 + 下一节点未签署 → 撤销 -->
                  <el-button v-if="r.fNodeState==='PDM_FLOWNODESTATE2' && r.fNodeNo!==1 && r.realyChecker===currentAccount && canRevokeNode(r)" link type="warning" size="small" @click="handleRevokeSign(r)">撤销</el-button>
                  <!-- 第一个待签署节点 + 当前账号是签署人 → 签署、退回 -->
                  <template v-else-if="r.fNodeState==='PDM_FLOWNODESTATE1' && isCurrentPendingNode(r) && isChecker(r)">
                    <el-button v-if="r.fNodeNo!==1" link type="primary" size="small" @click="showSignDialog(r,'sign')">签署</el-button>
                    <el-button v-if="r.fNodeNo!==1 && hasPerms('UNCHK')" link type="danger" size="small" @click="showSignDialog(r,'return')">退回</el-button>
                  </template>
                  <!-- 可选签署人 + 第一节点未提交（即流程未提交） -->
                  <el-button v-if="r.fNodeState==='PDM_FLOWNODESTATE1' && r.isCanSelect && canSubmitFlow && r.fNodeNo!==1" link type="primary" size="small" @click="showCheckerDialog(r)">选择签署人</el-button>
                </template>
              </el-table-column>
            </el-table>
          </template>
        </el-card>
      </el-tab-pane>

      <!-- 选择流程模板 -->
      <el-dialog v-model="showTemplateDialog" title="选择流程模板" width="600px">
        <el-table :data="flowTemplates" border stripe size="small" highlight-current-row @row-click="selectedTemplate=$event" max-height="400">
          <el-table-column type="index" label="#" width="40" />
          <el-table-column prop="flowName" label="模板名称" min-width="140" />
          <el-table-column prop="flowCode" label="编码" width="120" />
          <el-table-column prop="flowDesc" label="描述" min-width="120" show-overflow-tooltip />
        </el-table>
        <template #footer>
          <el-button @click="showTemplateDialog=false">取消</el-button>
          <el-button type="primary" :disabled="!selectedTemplate" @click="handleStartFlow">确定</el-button>
        </template>
      </el-dialog>

      <!-- 签署/退回意见弹窗 -->
      <el-dialog v-model="signDialogVisible" :title="signMode==='sign'?'签署意见':'退回意见'" width="400px">
        <el-input v-model="signComment" type="textarea" :rows="3" :placeholder="signMode==='sign'?'请输入签署意见':'请输入退回原因'" />
        <template #footer>
          <el-button @click="signDialogVisible=false">取消</el-button>
          <el-button type="primary" @click="handleSignSubmit">确定</el-button>
        </template>
      </el-dialog>

      <!-- 选择签署人弹窗 -->
      <el-dialog v-model="checkerDialogVisible" title="选择签署人" width="400px">
        <el-table :data="signingUsers" border stripe size="small" highlight-current-row @row-click="selectedChecker=$event" max-height="300">
          <el-table-column prop="account" label="账号" width="120" />
          <el-table-column prop="accountName" label="姓名" min-width="120" />
        </el-table>
        <template #footer>
          <el-button @click="checkerDialogVisible=false">取消</el-button>
          <el-button type="primary" :disabled="!selectedChecker" @click="handleChooseCheckerSubmit">确定</el-button>
        </template>
      </el-dialog>

      <!-- 节点属性弹窗 -->
      <el-dialog v-model="nodePropsVisible" title="节点属性" width="500px">
        <el-descriptions :column="1" border size="small">
          <el-descriptions-item v-for="f in nodePropsFields" :key="f.name" :label="f.label">
            <!-- BIT 开关类字段 -->
            <el-switch v-if="f.name==='isCanSelect'||f.name==='haveTask'" :model-value="nodePropsData[f.name]" disabled size="small" />
            <!-- 签署人 -->
            <template v-else-if="f.name==='checker'||f.name==='realyChecker'">
              {{ ausrMap[nodePropsData[f.name]] || nodePropsData[f.name] || '-' }}
            </template>
            <!-- 节点状态 -->
            <template v-else-if="f.name==='fNodeState'">
              {{ nodeStateMap[nodePropsData[f.name]] || nodePropsData[f.name] || '-' }}
            </template>
            <!-- 节点事件 -->
            <template v-else-if="f.name==='fNodeEvent'">
              {{ nodeEventMap[nodePropsData[f.name]] || nodePropsData[f.name] || '-' }}
            </template>
            <!-- 节点任务 -->
            <template v-else-if="f.name==='fNodeTask'">
              {{ ptaskMap[nodePropsData[f.name]] || nodePropsData[f.name] || '-' }}
            </template>
            <!-- 日期 -->
            <template v-else-if="f.name==='checkDate'&&nodePropsData[f.name]">
              {{ nodePropsData[f.name]?.split('T')[0] || '-' }}
            </template>
            <!-- 默认 -->
            <template v-else>
              {{ nodePropsData[f.name] != null ? nodePropsData[f.name] : '-' }}
            </template>
          </el-descriptions-item>
        </el-descriptions>
      </el-dialog>

      <!-- 附件 -->
      <el-tab-pane label="附件" name="attachments">
        <el-card shadow="never">
          <div class="mb-2">
            <el-upload :action="`/api/PDMATH/upload?athClass=CHNG&objectId=${chngId}`"
              :headers="uploadHeaders" :on-success="handleAttachSuccess" :show-file-list="false"
              accept="*" multiple>
              <el-button type="primary" size="small">上传附件</el-button>
            </el-upload>
          </div>
          <el-table :data="attachments" border stripe size="small" max-height="500">
            <el-table-column type="index" label="#" width="40" />
            <el-table-column prop="fileName" label="文件名" min-width="200" show-overflow-tooltip />
            <el-table-column prop="athDesc" label="描述" min-width="130" show-overflow-tooltip />
            <el-table-column prop="creator" label="上传人" width="90">
              <template #default="{row:r}">{{ ausrMap[r.creator]||r.creator||'-' }}</template>
            </el-table-column>
            <el-table-column prop="createDate" label="上传时间" width="110">
              <template #default="{row:r}">{{ r.createDate?.split('T')[0]||'-' }}</template>
            </el-table-column>
            <el-table-column label="操作" width="130" fixed="right">
              <template #default="{ row: athRow }">
                <el-button link type="primary" size="small" @click="handleDownloadAttach(athRow)">下载</el-button>
                <el-button link type="danger" size="small" @click="handleDeleteAttach(athRow)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-tab-pane>
    </el-tabs>

    <!-- 选择对象弹窗（公共控件） -->
    <SelectObjectDialog v-model:visible="showAddObjDialog" :exclude-object-ids="existingObjectIds" @confirm="onAddObjConfirm" />
    <SelectObjectDialog v-model:visible="showCollectDialog" :exclude-object-ids="existingObjectIds" :object-class="collectObjectClass" @confirm="onCollectConfirm" />

    <!-- 编辑关联对象 Dialog（ACLN 驱动） -->
    <el-dialog v-model="editObjVisible" title="编辑关联对象" width="500px" @close="resetEditObjForm" @open="loadEditObjFields">
      <el-form ref="editObjFormRef" :model="editObjForm" label-width="100px">
        <template v-for="f in editObjFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editObjRules(f)">
            <el-select v-if="f.columnname==='resultState'" v-model="editObjForm.resultState" style="width:100%" clearable filterable>
              <el-option v-for="d in dicLifecycleState" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-input v-else v-model="editObjForm[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="editObjVisible=false">取消</el-button>
        <el-button type="primary" :loading="editObjSubmitLoading" @click="handleEditObjSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- 编辑变更单 Dialog -->
    <el-dialog v-model="editVisible" title="编辑变更单" width="650px" @close="resetEditForm" @open="loadEditFields">
      <el-form ref="editFormRef" :model="editForm" label-width="110px">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-select v-if="f.columnname==='changeType'" v-model="editForm.changeType" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicChangeType" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='changeCauseType'" v-model="editForm.changeCauseType" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicChangeCause" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='changeLevel'" v-model="editForm.changeLevel" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicChangeLevel" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='state'" v-model="editForm.state" style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in dicState" :key="d.dicCode" :label="d.dicName||d.dicCode" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='changePerson'||f.columnname==='dutyPerson'"
              v-model="editForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-date-picker v-else-if="f.columnname==='startDate'||f.columnname==='endDate'" v-model="editForm[f.columnname]" type="date" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else-if="f.columnname==='remark'||f.columnname==='changeDesc'" v-model="editForm[f.columnname]" type="textarea" :rows="3" :readonly="f.isreadonly" />
            <el-switch v-else-if="f.columnname==='isComplete'" v-model="editForm.isComplete" :disabled="f.isreadonly" />
            <el-input v-else v-model="editForm[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="editVisible=false">取消</el-button>
        <el-button type="primary" :loading="editSubmitLoading" @click="handleEditSubmit">确定</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ChangeEngineeringDetail" });
import { ref, reactive, computed, watch, onMounted, onActivated } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { useRoute, useRouter } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import { hasPerms } from "@/utils/auth";
import { handleAliveRoute } from "@/router/utils";
import { useMultiTagsStoreHook } from "@/store/modules/multiTags";
import SelectObjectDialog from "@/components/SelectObjectDialog/index.vue";
import { getTableConfig, getById, update, addObject, updateObject, removeObject, collectObjects, collectBom, collectRelated, getChngObjTableConfig, type ChngObjDto } from "@/api/chng";

const route = useRoute();
const router = useRouter();
const chngId = ref(Number(route.query.id) || 0);
const activeTab = ref("info");
const detail = ref<any>({});
const detailFields = ref<any[]>([]);
const viewObjects = ref<any[]>([]);
const viewConfig = ref<any[]>([]);
const viewColumns = computed(() => viewConfig.value.filter((c: any) => c.isvisable).sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0)));
const attachments = ref<any[]>();

// 字典/用户
const ausrList = ref<any[]>([]);
const ausrMap = ref<Record<string, string>>({});
const dicChangeType = ref<any[]>([]);
const dicChangeCause = ref<any[]>([]);
const dicChangeLevel = ref<any[]>([]);
const dicState = ref<any[]>([]);
const dicLifecycleState = ref<any[]>([]);
const dicFlowState = ref<any[]>([]);
const dicNodeEvent = ref<any[]>([]);
const dicNodeState = ref<any[]>([]);
const ptaskList = ref<any[]>([]);
const ddclNameMap = ref<Record<string, string>>({});
const partClassMap = ref<Record<string, string>>({});
const dicChangeTypeMap = computed(() => { const m: Record<string, string> = {}; dicChangeType.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const dicChangeCauseMap = computed(() => { const m: Record<string, string> = {}; dicChangeCause.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const dicChangeLevelMap = computed(() => { const m: Record<string, string> = {}; dicChangeLevel.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const stateMap = computed(() => { const m: Record<string, string> = {}; dicState.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const lifecycleStateMap = computed(() => { const m: Record<string, string> = {}; dicLifecycleState.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const flowStateMap = computed(() => { const m: Record<string, string> = {}; dicFlowState.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const nodeEventMap = computed(() => { const m: Record<string, string> = {}; dicNodeEvent.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const nodeStateMap = computed(() => { const m: Record<string, string> = {}; dicNodeState.value.forEach((d: any) => m[d.dicCode] = d.dicName || d.dicCode); return m; });
const ptaskMap = computed(() => { const m: Record<number, string> = {}; ptaskList.value.forEach((t: any) => m[t.id] = t.taskDesc || t.taskCode || ("任务#" + t.id)); return m; });
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";

const uploadHeaders = computed(() => {
  const token = storageLocal().getItem<any>("user-info")?.accessToken ?? "";
  return { Authorization: `Bearer ${token}` };
});

const dateFields = new Set(["startDate", "endDate", "createDate", "StartDate", "EndDate", "CreateDate"]);
const viewDateFields = new Set(["createDate", "updateDate", "CreateDate", "UpdateDate"]);
function isDateCol(name: string) { return dateFields.has(name); }
function isViewDateCol(name: string) { return viewDateFields.has(name); }
function stateType(s: string) {
  const m: Record<string, string> = { PDM_STATE1: "info", PDM_STATE2: "warning", PDM_STATE3: "", PDM_STATE4: "success", PDM_STATE5: "danger" };
  return m[s] || "info";
}

function goBack() { router.back(); }

async function loadAusr() {
  const r = await http.get<any>("/api/AUSR?pageSize=9999");
  if (r.code === 200) {
    ausrList.value = r.data.items || [];
    const m: Record<string, string> = {};
    ausrList.value.forEach((u: any) => m[u.account] = u.accountName || u.account);
    ausrMap.value = m;
  }
}

async function loadDic() {
  const [r1, r2, r3, r4, r5, r6, r7, r8] = await Promise.all([
    http.get<any>("/api/ADIC?pageSize=500&dicClass=变更类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=变更原因类型"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=紧急度"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=PDM生命周期状态"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=生命周期状态"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=流程状态"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=流程节点事件"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=流程节点状态"),
  ]);
  if (r1.code === 200) dicChangeType.value = r1.data.items || [];
  if (r2.code === 200) dicChangeCause.value = r2.data.items || [];
  if (r3.code === 200) dicChangeLevel.value = r3.data.items || [];
  if (r4.code === 200) dicState.value = r4.data.items || [];
  if (r5.code === 200) dicLifecycleState.value = r5.data.items || [];
  if (r6.code === 200) dicFlowState.value = r6.data.items || [];
  if (r7.code === 200) dicNodeEvent.value = r7.data.items || [];
  if (r8.code === 200) dicNodeState.value = r8.data.items || [];
}

async function loadPtasks() {
  const r = await http.get<any>("/api/PTASK", { params: { pageSize: 9999 } });
  if (r.code === 200) ptaskList.value = r.data.items || [];
}

async function loadDdcl() {
  const r = await http.get<any>("/api/DDCL", { params: { pageSize: 999 } });
  if (r.code === 200) {
    const m: Record<string, string> = {};
    (r.data.items || []).forEach((d: any) => m[d.fileClassCode] = d.fileClassName);
    ddclNameMap.value = m;
  }
}

async function loadPartClass() {
  const r = await http.get<any>("/api/ADIC", { params: { pageSize: 500, dicClass: "零部件分类" } });
  if (r.code === 200) {
    const m: Record<string, string> = {};
    (r.data.items || []).forEach((d: any) => m[d.dicCode] = d.dicName);
    partClassMap.value = m;
  }
}

async function loadDetail() {
  if (!chngId.value) return;
  try {
    const r = await getById(chngId.value);
    if (r.code === 200) detail.value = toCamelKeys(r.data);
  } catch { detail.value = {}; }
  try {
    const res = await getTableConfig();
    if (res.code === 200) {
      detailFields.value = (res.data.columns || [])
        .filter((c: any) => { const cn = (c.columnname || '').toLowerCase(); return cn !== 'id'; })
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({ ...c, columnname: camelName(c.columnname || ''), chname: c.chname }));
    }
  } catch { detailFields.value = []; }
}

// 加载关联对象视图配置（CHNGOBJVIEW ACLN）
async function loadViewConfig() {
  try {
    const r = await http.get<any>("/api/CHNG/chngobjview-table-config");
    if (r.code === 200) {
      const raw = Array.isArray(r.data) ? r.data : (r.data?.columns || []);
      viewConfig.value = raw.map((c: any) => ({
        ...c,
        columnname: ((c.columnname || c.columnName || c.ColumnName) || '')[0]?.toLowerCase() + ((c.columnname || c.columnName || c.ColumnName) || '').slice(1),
        chname: c.chname || c.columnname || "",
        isvisable: c.isvisable ?? c.isVisable ?? c.IsVisable ?? true,
        displayindex: c.displayindex ?? c.displayIndex ?? c.DisplayIndex ?? 0,
        colwidth: c.colwidth || 100
      }));
    }
  } catch { viewConfig.value = []; }
}

// 加载关联对象数据（CHNGOBJVIEW 视图）
async function loadViewObjects() {
  if (!chngId.value) return;
  try {
    const r = await http.get<any>(`/api/CHNG/${chngId.value}/objects-view`, { params: { pageSize: 500 } });
    if (r.code === 200) viewObjects.value = (r.data.items || []).map(toCamelKeys);
  } catch { viewObjects.value = []; }
}

// ====== 审批流 ======
const flowData = ref<{ flow: any; nodes: any[] }>({ flow: null, nodes: [] });
const flowTemplates = ref<any[]>([]);
// ====== 添加/收集对象 ======
const showAddObjDialog = ref(false);
const showCollectDialog = ref(false);
const collectObjectClass = ref("");
const collectMode = ref("");
const selectedObjRows = ref<any[]>([]);
const existingObjectIds = computed(() => viewObjects.value.map((o: any) => o.objectId).filter(Boolean));

function handleAddObj() { collectObjectClass.value = ""; showAddObjDialog.value = true; }

async function handleCollect(cmd: string) {
  collectObjectClass.value = cmd === 'doc' ? 'PDDFL' : cmd === 'part' ? 'PDMAT' : '';
  collectMode.value = cmd;
  showCollectDialog.value = true;
}

async function onAddObjConfirm(rows: any[]) {
  if (!rows.length) return;
  const payload = rows.map((r: any) => ({
    ObjectClass: r.objectClass, ObjectId: String(r.objectId),
    ObjectVersion: r.objectVersion || r.lastVersion || 'A1.0'
  }));
  const res = await collectObjects(chngId.value, payload);
  if (res?.code === 200) ElMessage.success(`成功添加 ${res.data.added} 个对象`);
  showAddObjDialog.value = false;
  await loadViewObjects();
}

async function onCollectConfirm(rows: any[]) {
  if (!rows.length) return;
  const payload = rows.map((r: any) => ({
    ObjectClass: r.objectClass, ObjectId: String(r.objectId),
    ObjectVersion: r.objectVersion || r.lastVersion || 'A1.0'
  }));
  let res: any;
  if (collectMode.value === 'doc' || collectMode.value === 'part') {
    res = await collectBom(chngId.value, payload);
  } else if (collectMode.value === 'related') {
    res = await collectRelated(chngId.value, payload);
  } else {
    res = await collectObjects(chngId.value, payload);
  }
  if (res?.code === 200) ElMessage.success(`成功添加 ${res.data.added} 个对象`);
  showCollectDialog.value = false;
  await loadViewObjects();
}

async function handleBatchDeleteObj() {
  if (!selectedObjRows.value.length) return;
  await ElMessageBox.confirm(`确定删除 ${selectedObjRows.value.length} 个关联对象?`, "批量删除", { type: "warning" });
  let ok = 0;
  for (const row of selectedObjRows.value) {
    const res = await removeObject(chngId.value, row.id);
    if (res.code === 200) ok++;
  }
  ElMessage.success(`删除成功 ${ok} 条`);
  selectedObjRows.value = [];
  await loadViewObjects();
}

// ====== 编辑/删除关联对象（ACLN 驱动） ======
const editObjVisible = ref(false);
const editObjSubmitLoading = ref(false);
const editObjFormRef = ref<FormInstance>();
const editObjFields = ref<any[]>([]);
const editingObjId = ref(0);
const editObjForm = reactive<any>({});

function editObjRules(f: any) { return f.isnotnull ? [{ required: true, message: f.chname + "不能为空", trigger: "blur" }] : []; }

async function loadEditObjFields() {
  try {
    const r = await getChngObjTableConfig();
    if (r.code === 200) {
      editObjFields.value = (r.data.columns || [])
        .filter((c: any) => {
          const cn = (c.columnname || '').toLowerCase();
          if (cn === 'id' || cn === 'chngid' || cn === 'creator' || cn === 'createdate'
            || cn === 'objectclass' || cn === 'objectid' || cn === 'objectdirid') return false;
          return !c.isreadonly;
        })
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({ ...c, columnname: camelName(c.columnname || ''), chname: c.chname, isreadonly: c.isreadonly, isnotnull: c.isnotnull || c.isNotNull || false }));
    }
  } catch { editObjFields.value = []; }
}

function handleEditObj(row: any) {
  editingObjId.value = row.id;
  Object.assign(editObjForm, { objectChangeDesc: row.objectChangeDesc || '', resultState: row.resultState || '', remark: row.remark || '' });
  editObjVisible.value = true;
}

function resetEditObjForm() { editObjFormRef.value?.resetFields(); }

async function handleEditObjSubmit() {
  const ok = await editObjFormRef.value?.validate().catch(() => false); if (!ok) return;
  editObjSubmitLoading.value = true;
  try {
    const payload: any = {};
    for (const f of editObjFields.value) {
      const pk = f.columnname[0]?.toUpperCase() + f.columnname.slice(1);
      const val = editObjForm[f.columnname];
      payload[pk] = (val === null || val === undefined) ? "" : String(val);
    }
    const res = await updateObject(chngId.value, editingObjId.value, payload);
    if (res.code === 200) { ElMessage.success("修改成功"); editObjVisible.value = false; await loadViewObjects(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
  finally { editObjSubmitLoading.value = false; }
}

async function handleDeleteObj(row: any) {
  await ElMessageBox.confirm("确定删除关联对象?", "删除确认", { type: "warning" });
  const res = await removeObject(chngId.value, row.id);
  if (res.code === 200) { ElMessage.success("删除成功"); await loadViewObjects(); }
  else ElMessage.error(res.message);
}

const showTemplateDialog = ref(false);
const selectedTemplate = ref<any>(null);

const canSubmitFlow = computed(() => {
  if (!flowData.value.flow || !flowData.value.nodes.length) return false;
  const firstNode = flowData.value.nodes.find((n: any) => n.fNodeNo === 1);
  return firstNode?.fNodeState === "PDM_FLOWNODESTATE1";
});

const canDeleteFlow = computed(() => {
  if (!flowData.value.flow || !flowData.value.nodes.length) return false;
  const executed = flowData.value.nodes.some((n: any) => n.fNodeNo !== 1 && n.fNodeState !== "PDM_FLOWNODESTATE1");
  return !executed;
});

function isChecker(node: any) {
  return node.checker === currentAccount || node.realyChecker === currentAccount || (node.checkRole && node.checkRole === currentAccount);
}

async function loadFlow() {
  if (!chngId.value) return;
  try { const r = await http.get<any>(`/api/CHNG/${chngId.value}/flow`); if (r.code === 200) flowData.value = r.data; } catch { flowData.value = { flow: null, nodes: [] }; }
}

watch(showTemplateDialog, async (v) => { if (v) { selectedTemplate.value = null; await loadFlowTemplates(); } });

async function loadFlowTemplates() {
  try { const r = await http.get<any>("/api/CHNG/flow-templates", { params: { changeType: detail.value.changeType } }); if (r.code === 200) flowTemplates.value = r.data.items || []; } catch { flowTemplates.value = []; }
}

async function handleStartFlow() {
  if (!selectedTemplate.value) return;
  try {
    const res = await http.request<any>("post", `/api/CHNG/${chngId.value}/start-flow`, { data: { flowTemplateId: selectedTemplate.value.id } });
    if (res.code === 200) { ElMessage.success("流程创建成功"); showTemplateDialog.value = false; await Promise.all([loadFlow(), loadDetail()]); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

async function handleSubmitFlow() {
  await ElMessageBox.confirm("确认提交审批流程？", "提交确认", { type: "info" });
  try {
    const res = await http.request<any>("post", `/api/CHNG/${chngId.value}/submit-flow`);
    if (res.code === 200) { ElMessage.success("流程已提交"); await Promise.all([loadFlow(), loadDetail()]); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

const signDialogVisible = ref(false);
const signMode = ref("sign");
const signComment = ref("");
const signTargetNode = ref<any>(null);

function showSignDialog(node: any, mode: string) {
  signTargetNode.value = node; signMode.value = mode; signComment.value = ""; signDialogVisible.value = true;
}

async function handleSignSubmit() {
  const node = signTargetNode.value; if (!node) return;
  try {
    let res: any;
    if (signMode.value === "sign") res = await http.request<any>("post", `/api/CHNG/${chngId.value}/sign-node`, { data: { nodeId: node.id, result: "同意", desc: signComment.value } });
    else res = await http.request<any>("post", `/api/CHNG/${chngId.value}/return-node`, { data: { nodeId: node.id, desc: signComment.value } });
    if (res.code === 200) { ElMessage.success(signMode.value === "sign" ? (res.data.allDone ? "全部签署完成！" : "签署成功") : "已退回"); signDialogVisible.value = false; await Promise.all([loadFlow(), loadDetail()]); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

async function handleRevokeSign(node: any) {
  await ElMessageBox.confirm(`确认撤销节点 "${node.fNodeName}" 的签署？`, "撤销确认", { type: "warning" });
  try {
    const res = await http.request<any>("post", `/api/CHNG/${chngId.value}/revoke-sign`, { data: { nodeId: node.id } });
    if (res.code === 200) { ElMessage.success("签署已撤销"); await Promise.all([loadFlow(), loadDetail()]); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

const checkerDialogVisible = ref(false);
const signingUsers = ref<any[]>([]);
const selectedChecker = ref<any>(null);
const checkerTargetNode = ref<any>(null);

async function showCheckerDialog(node: any) {
  checkerTargetNode.value = node; selectedChecker.value = null;
  try { const r = await http.get<any>("/api/CHNG/signing-users"); if (r.code === 200) signingUsers.value = r.data.items || []; } catch { signingUsers.value = []; }
  checkerDialogVisible.value = true;
}

async function handleChooseCheckerSubmit() {
  const node = checkerTargetNode.value; if (!node || !selectedChecker.value) return;
  try {
    const res = await http.request<any>("put", `/api/CHNG/${chngId.value}/choose-checker`, { data: { nodeId: node.id, checker: selectedChecker.value.account } });
    if (res.code === 200) { ElMessage.success("签署人已更新"); checkerDialogVisible.value = false; await loadFlow(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

async function handleDeleteFlow() {
  await ElMessageBox.confirm("确认删除审批流程？", "删除确认", { type: "warning" });
  try {
    const res = await http.request<any>("delete", `/api/CHNG/${chngId.value}/flow`);
    if (res.code === 200) { ElMessage.success("流程已删除"); await Promise.all([loadFlow(), loadDetail()]); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message || "请求异常"); }
}

const nodePropsVisible = ref(false);
const nodePropsData = ref<any>({});
const nodePropsFields = ref<any[]>([]);

async function loadNodePropsConfig() {
  try {
    const r = await http.get<any>("/api/ACLN", { params: { tableName: "AFLOWN", pageSize: 200 } });
    if (r.code === 200) {
      nodePropsFields.value = (r.data.items || [])
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          name: ((c.columnname || "")[0]?.toLowerCase() + (c.columnname || "").slice(1)) || "",
          label: c.chname || c.columnname || ""
        }));
    }
  } catch { nodePropsFields.value = []; }
}

function showNodeProps(node: any) {
  nodePropsData.value = node;
  if (nodePropsFields.value.length === 0) loadNodePropsConfig();
  nodePropsVisible.value = true;
}

const isCurrentPendingNode = (node: any) => {
  const nodes = flowData.value.nodes || [];
  for (const n of nodes) {
    if (n.fNodeState === 'PDM_FLOWNODESTATE2') continue;
    return n.id === node.id;
  }
  return false;
};

// 撤销按钮：下一个节点已签署时不可撤销
const canRevokeNode = (node: any) => {
  const nodes = flowData.value.nodes || [];
  const nextNode = nodes.find((n: any) => n.fNodeNo === node.fNodeNo + 1);
  return !nextNode || nextNode.fNodeState !== 'PDM_FLOWNODESTATE2';
};

async function refreshAll() {
  await Promise.all([loadDetail(), loadViewObjects(), loadAttachments()]);
}

onMounted(async () => {
  await Promise.all([loadAusr(), loadDic(), loadPtasks(), loadDdcl(), loadPartClass(), loadViewConfig(), loadFlow()]);
  await refreshAll();
  // keepAlive 标签页管理
  const currentRoute = router.currentRoute.value;
  currentRoute.name = "ChangeEngineeringDetail";
  currentRoute.meta.keepAlive = true;
  handleAliveRoute({ name: "ChangeEngineeringDetail" } as any, "add");
  const tagStore = useMultiTagsStoreHook();
  if (!tagStore.multiTags.some((t: any) => t.path === currentRoute.path)) {
    tagStore.handleTags("push", {
      path: currentRoute.path,
      query: currentRoute.query,
      name: "ChangeEngineeringDetail",
      meta: { ...currentRoute.meta, title: detail.value.changeName || "变更单详情", keepAlive: true }
    });
  }
});

onActivated(async () => { if (chngId.value) await refreshAll(); });
</script>

<style scoped>
.p-4{padding:16px}.mb-4{margin-bottom:16px}.mb-2{margin-bottom:8px}.mt-2{margin-top:8px}.mb-3{margin-bottom:12px}
.flex{display:flex}.justify-between{justify-content:space-between}.justify-end{justify-content:flex-end}
.items-center{align-items:center}.gap-2{gap:8px}.text-lg{font-size:18px}.font-medium{font-weight:500}
.detail-tabs :deep(.el-tabs__header){margin-bottom:12px}
.add-obj-container{display:flex;gap:12px;height:480px}
.add-obj-left{width:240px;min-width:240px;overflow:auto;border:1px solid #e4e7ed;border-radius:4px;padding:8px}
.add-obj-right{flex:1;overflow:auto}
.tree-search{margin-bottom:8px}
</style>
