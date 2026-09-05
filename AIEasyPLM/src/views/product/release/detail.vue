<template>
  <div class="p-4" v-loading="pageLoading">
    <el-page-header @back="goBack" :title="pageTitle" class="mb-4" />
    <el-tabs v-model="activeTab" type="border-card" @tab-change="onTabChange">
      <el-tab-pane label="基本信息" name="info">
        <el-card shadow="never">
          <template #header>
            <div class="flex justify-between items-center">
              <span class="text-base font-medium">发放单信息</span>
              <el-button type="primary" size="small" :disabled="detail.state!=='PDM_STATE1'" @click="showEditDialog=true">编辑</el-button>
            </div>
          </template>
          <el-descriptions :column="2" border>
            <el-descriptions-item v-for="f in infoFields" :key="f.columnname" :label="f.chname" :span="f.columnname==='sendDesc'||f.columnname==='remark'?2:1">
              <el-tag v-if="f.columnname==='state'" size="small" :type="detail.state==='PDM_STATE1'?'info':detail.state==='PDM_STATE4'?'success':'warning'">{{ stateName(detail.state) }}</el-tag>
              <span v-else-if="f.columnname==='sender'||f.columnname==='receiver'||f.columnname==='creator'">{{ userMap[detail[f.columnname]]||detail[f.columnname]||'-' }}</span>
              <span v-else-if="isDateCol(f.columnname)&&detail[f.columnname]">{{ detail[f.columnname]?.split('T')[0] }}</span>
              <span v-else>{{ detail[f.columnname] ?? '' }}</span>
            </el-descriptions-item>
          </el-descriptions>
        </el-card>
      </el-tab-pane>

      <el-tab-pane label="关联对象" name="objects" lazy>
        <el-card shadow="never">
          <template #header>
            <div class="flex justify-between items-center">
              <span>关联对象</span>
              <div class="flex gap-2">
                <el-button type="primary" size="small" @click="showAddObjDialog=true">添加对象</el-button>
                <el-button type="danger" size="small" :disabled="selectedObjs.length===0" @click="handleBatchRemoveObj">移除选中</el-button>
              </div>
            </div>
          </template>
          <el-table :data="objList" border stripe @selection-change="s=>selectedObjs=s" row-key="id">
            <el-table-column type="selection" width="45" /><el-table-column type="index" label="#" width="50" />
            <el-table-column prop="objectName" label="对象名称" min-width="160" />
            <el-table-column prop="objectCode" label="对象编码" width="120" />
            <el-table-column label="类型" width="80"><template #default="{row}"><el-tag size="small" type="primary">文档</el-tag></template></el-table-column>
            <el-table-column prop="objectVer" label="版本" width="80" />
            <el-table-column prop="creator" label="创建人" width="100"><template #default="{row}">{{ userMap[row.creator]||row.creator||'-' }}</template></el-table-column>
            <el-table-column prop="createDate" label="创建时间" width="140"><template #default="{row}">{{ row.createDate?.split('T')[0] }}</template></el-table-column>
            <el-table-column label="操作" width="80" fixed="right"><template #default="{row}"><el-button link type="danger" size="small" @click="handleRemoveObj(row)">移除</el-button></template></el-table-column>
          </el-table>
        </el-card>
      </el-tab-pane>

      <el-tab-pane label="附件" name="attachments" lazy>
        <AttachmentPanel :ath-class="'PSND'" :object-id="psndId" :editable="detail.state==='PDM_STATE1'" />
      </el-tab-pane>

      <el-tab-pane label="审批流程" name="flow" lazy>
        <ApprovalFlowPanel ref="flowPanelRef" :api-prefix="'/api/PSND'" :object-id="psndId" :editable="detail.state==='PDM_STATE1'||detail.state==='PDM_STATE2'" :user-map="userMap" :current-account="currentAccount" @refreshed="loadDetail" />
      </el-tab-pane>
    </el-tabs>

    <el-dialog v-model="showEditDialog" title="编辑发放单" width="550px" @open="loadInfoEditFields">
      <el-form ref="editFormRef" :model="editForm" label-width="100px">
        <template v-for="f in infoEditFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname">
            <el-select v-if="f.columnname==='sender'||f.columnname==='receiver'" v-model="editForm[f.columnname]" filterable clearable style="width:100%"><el-option v-for="u in userList" :key="u.account" :label="u.accountName||u.account" :value="u.account" /></el-select>
            <el-date-picker v-else-if="isDateCol(f.columnname)" v-model="editForm[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" />
            <el-input v-else v-model="editForm[f.columnname]" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer><el-button @click="showEditDialog=false">取消</el-button><el-button type="primary" :loading="editSubmitting" @click="handleSaveInfo">保存</el-button></template>
    </el-dialog>

    <SelectObjectDialog v-model:visible="showAddObjDialog" :exclude-object-ids="existingObjectIds" @confirm="onAddObjConfirm" />
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProductReleaseDetail" });
import { ref, reactive, computed, onMounted, watch } from "vue";
import { useRouter, useRoute } from "vue-router";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import { storageLocal } from "@pureadmin/utils";
import AttachmentPanel from "@/components/AttachmentPanel/index.vue";
import SelectObjectDialog from "@/components/SelectObjectDialog/index.vue";
import ApprovalFlowPanel from "@/components/ApprovalFlowPanel/index.vue";
import { getById, update, getObjects, addObject, removeObject, type PsndDto, type PsndObjDto } from "@/api/psnd";

const router = useRouter(); const route = useRoute();
const psndId = computed(() => Number(route.query.id) || 0);
const pageLoading = ref(false); const activeTab = ref("info");
const detail = reactive<PsndDto>({ id: 0 });
const pageTitle = computed(() => detail.sendName ? `发放单详情 - ${detail.sendName}` : '发放单详情');
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";
function goBack() { router.push({ name: "ProductRelease" }); }

const userMap = ref<Record<string,string>>({}); const userList = ref<any[]>([]);
const dicState = ref<any[]>([]);

async function loadDic() {
  const [r1, r2] = await Promise.all([http.get<any>("/api/AUSR?pageSize=9999"), http.get<any>("/api/ADIC?pageSize=500&dicClass=生命周期状态")]);
  if (r1.code===200) { const m: Record<string,string>={}; (r1.data.items||[]).forEach((u:any)=>m[u.account]=u.accountName||u.account); userMap.value=m; userList.value=r1.data.items||[]; }
  if (r2.code===200) dicState.value=r2.data.items||[];
}
function stateName(s?:string) { const f = dicState.value.find((d:any)=>d.dicCode===s); return f?.dicName||s||'-'; }
const dateFields = new Set(["sendDate","receiveDate","indate","createDate"]);
function isDateCol(n:string) { return dateFields.has(n); }

const infoFields = ref<any[]>([]); const tableConfigAll = ref<any[]>([]);
async function loadDetail() {
  pageLoading.value = true;
  try {
    const r = await getById(psndId.value);
    if (r.code===200) Object.assign(detail, toCamelKeys(r.data));
    try {
      const tr = await http.get<any>("/api/PSND/table-config");
      if (tr.code===200) {
        const raw = Array.isArray(tr.data) ? tr.data : (tr.data?.columns || []);
        tableConfigAll.value = raw.map((c:any)=>({...c, columnname:camelName(c.columnname||c.columnName||''), chname:c.chname}));
        infoFields.value = tableConfigAll.value.filter((c:any)=>c.isvisable&&c.columnname!=='id').sort((a:any,b:any)=>(a.displayindex||0)-(b.displayindex||0));
      }
    } catch {}
  } catch { ElMessage.error("加载失败"); }
  finally { pageLoading.value = false; }
}

const showEditDialog = ref(false); const editFormRef = ref<FormInstance>(); const editSubmitting = ref(false);
const infoEditFields = ref<any[]>([]); const editForm = reactive<any>({});
function loadInfoEditFields() { Object.assign(editForm, toCamelKeys(detail)); infoEditFields.value = tableConfigAll.value.filter((c:any)=>{ const cn=c.columnname.toLowerCase(); return cn!=='id'&&cn!=='creator'&&cn!=='createdate'&&cn!=='flowcode'&&cn!=='state'&&!(c.isreadonly); }).map((c:any)=>({...c, columnname:camelName(c.columnname||'')})); }
async function handleSaveInfo() {
  editSubmitting.value = true;
  try {
    const payload: any = {};
    for (const k of Object.keys(editForm)) { if (editForm[k] !== undefined && editForm[k] !== (detail as any)[k]) { payload[k[0].toUpperCase() + k.slice(1)] = editForm[k]; } }
    if (Object.keys(payload).length === 0) { showEditDialog.value = false; editSubmitting.value = false; return; }
    const r = await update(psndId.value, payload);
    if (r.code===200) { ElMessage.success("保存成功"); showEditDialog.value = false; loadDetail(); }
    else ElMessage.error(r.message);
  } catch (e: any) { ElMessage.error(e?.message); }
  finally { editSubmitting.value = false; }
}

const objList = ref<PsndObjDto[]>([]); const selectedObjs = ref<PsndObjDto[]>([]);
const existingObjectIds = computed(() => objList.value.map(o => String(o.objectId)).filter(Boolean));
async function loadObjects() { try { const r = await getObjects(psndId.value); if (r.code===200) objList.value = (r.data.items||[]).map(toCamelKeys); } catch {} }

const showAddObjDialog = ref(false);
function onAddObjConfirm(rows: any[]) {
  Promise.all(rows.map(async (obj) => {
    await addObject(psndId.value, { ObjectClass: obj.objectClass || 'PDDFL', ObjectId: String(obj.objectId || obj.id), ObjectVer: obj.objectVersion || obj.lastVersion || 'A1.0' });
  })).then(() => { loadObjects(); ElMessage.success("添加完成"); });
}

async function handleRemoveObj(row: PsndObjDto) { await ElMessageBox.confirm("确定移除?", "确认", { type: "warning" }); const r = await removeObject(psndId.value, row.id); if (r.code===200) { ElMessage.success("移除成功"); loadObjects(); } else ElMessage.error(r.message); }
async function handleBatchRemoveObj() { if (!selectedObjs.value.length) return; await ElMessageBox.confirm(`确定移除${selectedObjs.value.length}个对象?`, "确认", { type: "warning" }); let f=0; for (const o of selectedObjs.value) { const r=await removeObject(psndId.value, o.id); if(r.code!==200) f++; } ElMessage.success(`完成${f>0?'，'+f+'条失败':''}`); selectedObjs.value=[]; loadObjects(); }

const flowPanelRef = ref<InstanceType<typeof ApprovalFlowPanel>>();
function onTabChange(tab: string) { if (tab==='objects') loadObjects(); else if (tab==='flow') flowPanelRef.value?.loadFlow(); }

watch(psndId, (v) => { if (v) loadDetail(); }, { immediate: true });
onMounted(() => { loadDic(); });
</script>
<style scoped>.p-4{padding:16px}.mb-4{margin-bottom:16px}.flex{display:flex}.justify-between{justify-content:space-between}.items-center{align-items:center}.gap-2{gap:8px}.text-base{font-size:15px}.font-medium{font-weight:500}</style>
