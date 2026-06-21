<template>
  <div class="detail-container">
    <!-- 左侧文件夹树 -->
    <div class="left-panel">
      <el-card shadow="never" class="tree-card">
        <div class="tree-search mb-2">
          <el-input v-model="treeFilter" placeholder="搜索目录..." clearable class="search-input" />
        </div>
        <el-tree
          ref="treeRef"
          :data="treeData"
          :props="{ label: 'dirName', children: 'children' }"
          node-key="id"
          :filter-node-method="filterNode"
          highlight-current
          default-expand-all
          :indent="12"
          @node-click="onNodeClick"
        >
          <template #default="{ data }">
            <div class="tree-node-wrapper" @mouseenter="hoverId=data.id" @mouseleave="hoverId=0">
              <span class="tree-node">
                <el-icon><FolderIcon /></el-icon>
                <span class="ml-2">{{ data.dirName }}</span>
              </span>
              <span v-show="hoverId===data.id" class="tree-actions">
                <el-button link type="primary" size="small" @click.stop="handleTreeAdd(data)">新增</el-button>
                <el-button v-if="!isRoot(data)" link type="warning" size="small" @click.stop="handleTreeEdit(data)">修改</el-button>
                <el-button v-if="!isRoot(data)" link type="danger" size="small" @click.stop="handleTreeDelete(data)">删除</el-button>
              </span>
            </div>
          </template>
        </el-tree>
      </el-card>
    </div>

    <!-- 右侧内容区 -->
    <div class="right-panel">
      <!-- 视图数据列表 -->
      <el-card shadow="never">
        <template #header>
          <div class="flex justify-between items-center">
            <div class="flex items-center" style="gap:4px">
              <el-button type="primary" size="small" @click="handleOpenDocDialog">新增文档</el-button>
              <el-button type="success" size="small" @click="handleOpenPartDialog">新增零部件</el-button>
              <el-divider direction="vertical" />
              <el-button size="small" @click="handleCheckIn" :disabled="!canCheckIn">🔓 检入</el-button>
              <el-button size="small" @click="handleCheckOut" :disabled="!canCheckOut">🔒 检出</el-button>
              <el-button size="small" @click="handleUndoCheckOut" :disabled="!canUndoCheckOut">↩️ 撤销检出</el-button>
              <el-dropdown trigger="click">
                <el-button size="small">更多 ▾</el-button>
                <template #dropdown>
                  <el-dropdown-menu>
                    <el-dropdown-item @click="handleAddExisting('PDDFL')">添加现有文档</el-dropdown-item>
                    <el-dropdown-item @click="handleAddExisting('PDMAT')">添加现有零部件</el-dropdown-item>
                    <el-dropdown-item divided :disabled="selectedRows.length===0" @click="handleRemoveSelected">移除对象</el-dropdown-item>
                  </el-dropdown-menu>
                </template>
              </el-dropdown>
            </div>
            <el-button size="small" @click="showColSetting=true">列设置</el-button>
          </div>
        </template>
        <el-table v-loading="viewLoading" :data="viewData" border stripe row-key="id" @selection-change="onSelectionChange">
          <el-table-column type="selection" width="40" />
          <el-table-column type="index" label="#" width="50" />
          <el-table-column v-for="col in viewColumns" :key="col.columnname" :prop="col.columnname"
            :label="col.chname" :min-width="col.colwidth||100" show-overflow-tooltip>
            <template #default="{ row }">
              <el-tag v-if="col.columnname==='checkoutStatus'" size="small" :type="row.checkoutStatus?'warning':'success'">{{ row.checkoutStatus?'检出':'检入' }}</el-tag>
              <el-tag v-else-if="col.columnname==='state'" size="small" :type="stateTagType(row.state)">{{ stateMap[row.state]||row.state||'-' }}</el-tag>
              <el-tag v-else-if="col.columnname==='objectClass'" size="small" :type="objectClassTag(row.objectClass)">{{ objectClassMap[row.objectClass]||row.objectClass||'-' }}</el-tag>
              <el-tag v-else-if="col.columnname==='objectType'" size="small" type="info">{{ (row.objectClass==='PDDFL' ? ddclNameMap[row.objectType] : partClassMap[row.objectType])||row.objectType||'-' }}</el-tag>
              <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
              <span v-else-if="isViewDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
              <span v-else>{{ row[col.columnname] ?? '' }}</span>
            </template>
          </el-table-column>
        <el-table-column label="操作" width="150" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="handleDetail(row)">详细</el-button>
            <el-button link type="danger" size="small" @click="handleDeleteObject(row)">删除</el-button>
          </template>
        </el-table-column>
        </el-table>
        <div class="mt-4 flex justify-end">
          <el-pagination v-model:current-page="viewPage" v-model:page-size="viewPageSize"
            :page-sizes="[20,50,100]" :total="viewTotal" layout="total,sizes,prev,pager,next,jumper"
            @size-change="loadViewData" @current-change="loadViewData" />
        </div>
      </el-card>
    </div>

    <!-- 列设置 — 直接从 ACLN 查询，参照数据字典页面逻辑 -->
    <el-dialog v-model="showColSetting" title="列设置 — 视图配置(PDDIROBJVIEW)" width="600px" @open="loadColSetting">
      <p class="mb-3">共 {{ colSettingData.length }} 条</p>
      <el-table :data="colSettingData" border stripe size="small">
        <el-table-column type="index" width="50" />
        <el-table-column prop="columnname" label="列名" width="160" />
        <el-table-column prop="chname" label="中文名" width="130" />
        <el-table-column prop="isvisable" label="列表显示" width="100">
          <template #default="{ row }">
            <el-switch v-model="row.isvisable" @change="toggleColVisible(row)" size="small" />
          </template>
        </el-table-column>
      </el-table>
      <template #footer><el-button @click="showColSetting=false">关闭</el-button></template>
    </el-dialog>

    <!-- 编辑目录弹窗 — 与产品库列表共用 ACLN 驱动表单 -->
    <el-dialog v-model="dialogVisible" :title="editId?'编辑目录':'新增子目录'" width="700px" @close="resetForm" @open="loadEditFields">
      <el-form ref="formRef" :model="form" label-width="100px" class="edit-form-grid">
        <template v-for="f in editFields" :key="f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editRules(f)">
            <el-switch v-if="f.columnname==='isSystem'" v-model="form[f.columnname]" :disabled="f.isreadonly" />
            <el-select v-else-if="f.columnname==='owner'" v-model="form[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-input-number v-else-if="f.columnname==='pId'" v-model="form[f.columnname]" :min="0" style="width:100%" :readonly="f.isreadonly" />
            <el-date-picker v-else-if="isDateCol(f.columnname)" v-model="form[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="form[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible=false">取消</el-button>
        <el-button type="primary" :loading="submitLoading" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- 新增文档弹窗 — ACLN 驱动，PDDFL + PDDVE -->
    <el-dialog v-model="showDocDialog" title="新增文档" width="750px" @close="resetDocForm" @open="loadDocFields">
      <el-form ref="docFormRef" :model="docForm" label-width="110px" class="edit-form-grid">
        <!-- PDDVE 版本字段（上方） -->
        <template v-for="f in verFields" :key="'ver-'+f.columnname">
          <el-form-item :label="f.chname" :prop="'ver_'+f.columnname" :rules="docRules(f)">
            <div v-if="isFileField(f)" class="flex items-center" style="gap:6px;width:100%">
              <el-input v-model="docForm['ver_'+f.columnname]" :readonly="f.isreadonly" style="flex:1" placeholder="选择文件后自动填充" />
              <input id="docFileInput" type="file" style="display:none" @change="onFileSelected" />
              <el-button size="small" @click="pickFile" class="pick-file-btn">选择</el-button>
            </div>
            <el-date-picker v-else-if="docDateFields.has(f.columnname)" v-model="docForm['ver_'+f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="docForm['ver_'+f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
        <!-- PDDFL 文档字段（下方） -->
        <template v-for="f in docFields" :key="'doc-'+f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="docRules(f)">
            <el-switch v-if="docBoolFields.has(f.columnname)" v-model="docForm[f.columnname]" :disabled="f.isreadonly" />
            <el-select v-else-if="f.columnname==='fileClassCode'" v-model="docForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in ddclList" :key="d.fileClassCode" :label="d.fileClassCode+' '+d.fileClassName" :value="d.fileClassCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='owner'||f.columnname==='creator'" v-model="docForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-date-picker v-else-if="docDateFields.has(f.columnname)" v-model="docForm[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="docForm[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="showDocDialog=false">取消</el-button>
        <el-button type="primary" :loading="docSubmitLoading" @click="handleDocSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- 添加现有对象弹窗（多选） -->
    <el-dialog v-model="showAddExistingDialog" :title="'添加现有'+(addExistingType==='PDMAT'?'零部件':'文档')" width="900px" @open="loadAddExistingList">
      <el-table :data="addExistingList" border stripe size="small"
        ref="addExistingTableRef" @selection-change="onAddExistingSelect" height="400">
        <el-table-column type="selection" width="40" />
        <el-table-column v-for="col in addExistingColumns" :key="col.columnname"
          :prop="col.columnname" :label="col.chname" :width="col.colwidth||120" show-overflow-tooltip>
          <template #default="{ row }">
            <template v-if="col.columnname==='checkoutStatus'">
              <el-tag size="small" :type="row.checkoutStatus?'warning':'success'">{{ row.checkoutStatus?'检出':'检入' }}</el-tag>
            </template>
            <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
            <span v-else-if="col.columnname==='fileClassCode'">{{ ddclNameMap[row.fileClassCode]||row.fileClassCode||'-' }}</span>
            <span v-else-if="col.columnname==='iType'">{{ partClassMap[row.iType]||row.iType||'-' }}</span>
            <span v-else-if="col.columnname==='createDate'">{{ row[col.columnname]?.split('T')[0]??'-' }}</span>
            <span v-else>{{ row[col.columnname] ?? '-' }}</span>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="showAddExistingDialog=false">取消</el-button>
        <el-button type="primary" :disabled="addExistingPickedList.length===0" @click="confirmAddExisting">确定添加({{ addExistingPickedList.length }})</el-button>
      </template>
    </el-dialog>

    <!-- 新增零部件弹窗 — ACLN 驱动，PDMAT + PDMVE -->
    <el-dialog v-model="showPartDialog" title="新增零部件" width="750px" @close="resetPartForm" @open="loadPartFields">
      <el-form ref="partFormRef" :model="partForm" label-width="110px" class="edit-form-grid">
        <!-- PDMAT 主表字段（上方） -->
        <template v-for="f in partFields" :key="'part-'+f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="partRules(f)">
            <el-switch v-if="docBoolFields.has(f.columnname)" v-model="partForm[f.columnname]" :disabled="f.isreadonly" />
            <el-select v-else-if="f.columnname==='owner'||f.columnname==='creator'" v-model="partForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-select v-else-if="f.columnname==='iType'" v-model="partForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly">
              <el-option v-for="d in partClassList" :key="d.dicCode" :label="d.dicName" :value="d.dicCode" />
            </el-select>
            <el-date-picker v-else-if="docDateFields.has(f.columnname)" v-model="partForm[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="partForm[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
        <!-- PDMVE 版本字段（下方） -->
        <template v-for="f in partVerFields" :key="'pver-'+f.columnname">
          <el-form-item :label="f.chname" :prop="'ver_'+f.columnname" :rules="partRules(f)">
            <el-date-picker v-if="docDateFields.has(f.columnname)" v-model="partForm['ver_'+f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="partForm['ver_'+f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="showPartDialog=false">取消</el-button>
        <el-button type="primary" :loading="partSubmitLoading" @click="handlePartSubmit">确定</el-button>
      </template>
    </el-dialog>

  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProductLibraryDetail" });
import { ref, reactive, watch, onMounted, onActivated, computed } from "vue";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { useRoute, useRouter } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import { handleAliveRoute } from "@/router/utils";
import { useMultiTagsStoreHook } from "@/store/modules/multiTags";
import FolderIcon from "~icons/ep/folder";

const route = useRoute();
const router = useRouter();
const treeRef = ref();
const treeData = ref<any[]>([]);
const treeFilter = ref("");
const currentNode = ref<any>(null);
const rootId = ref(0);

// 视图数据
const viewData = ref<any[]>([]);
const viewLoading = ref(false);
const viewPage = ref(1);
const viewPageSize = ref(20);
const viewTotal = ref(0);
const viewConfig = ref<any[]>([]);
const allViewColumns = computed(() => [...viewConfig.value].sort((a,b) => (a.displayindex||0) - (b.displayindex||0)));
const viewColumns = computed(() => allViewColumns.value.filter(c => c.isvisable));
const viewDateFields = new Set(["createDate","updateDate","CreateDate","UpdateDate"]);
const objectClassMap: Record<string, string> = { PDDFL: "文档", PDMAT: "零部件" };
function objectClassTag(code: string) { return code === "PDDFL" ? "" : code === "PDMAT" ? "warning" : "info"; }
function isViewDateCol(n:string) { return viewDateFields.has(n); }
const hoverId = ref(0);
const ausrList = ref<any[]>([]);
const ausrMap = ref<Record<string,string>>({});
const ddclNameMap = ref<Record<string,string>>({});
const partClassMap = ref<Record<string,string>>({});
const stateMap = ref<Record<string,string>>({});
function stateTagType(code: string) {
  const name = (stateMap.value[code] || code).toLowerCase();
  if (name.includes("发布")) return "success";
  if (name.includes("作废")) return "danger";
  if (name.includes("归档")) return "info";
  if (name.includes("工作")) return "warning";
  return "";
}
const currentAccount = storageLocal().getItem<any>("user-info")?.username ?? "";

watch(treeFilter, (v) => treeRef.value?.filter(v));

function filterNode(val: string, data: any) {
  if (!val) return true;
  return (data.dirName||'').toLowerCase().includes(val.toLowerCase());
}

function isRoot(data: any) { return data.id === rootId.value; }

// 以指定节点为根构建树：取该节点+所有后代
function buildTreeFromRoot(allItems: any[], rootId: number): any[] {
  const map = new Map<number, any>();
  allItems.forEach(i => { i.children = []; map.set(i.id, i); });
  // 递归挂载子节点
  const attachChildren = (pid: number) => {
    const children: any[] = [];
    allItems.forEach(i => { if (i.pId === pid) { children.push(i); attachChildren(i.id); } });
    if (map.has(pid)) map.get(pid)!.children = children;
    return children;
  };
  const root = map.get(rootId);
  if (!root) return [];
  attachChildren(rootId);
  return [root];
}

const TREE_NODE_KEY = "product-library-detail-node-id";

async function loadTree() {
  const r = await http.get<any>("/api/PDDIR?pageSize=9999");
  if (r.code === 200) {
    let id = Number(route.query.id);
    // query 丢失时从 sessionStorage 恢复
    if (!id) {
      const saved = sessionStorage.getItem(TREE_NODE_KEY);
      if (saved) id = Number(saved);
    }
    if (id) {
      rootId.value = id;
      sessionStorage.setItem(TREE_NODE_KEY, String(id));
      treeData.value = buildTreeFromRoot(r.data.items || [], id);
      const node = (r.data.items||[]).find((x:any) => x.id === id);
      if (node) currentNode.value = node;
    }
    await loadViewData();
  }
}

async function loadViewConfig() {
  try {
    const r = await http.get<any>("/api/ACLN", { params: { pageSize: 500, tableName: "PDDIROBJVIEW" } });
    if (r.code === 200) {
      viewConfig.value = (r.data.items || []).map((c: any) => ({
        ...c,
        columnname: ((c.columnname || c.columnName || "")[0]?.toLowerCase() + (c.columnname || c.columnName || "").slice(1)) || "",
        chname: c.chname || c.chName || "",
        isvisable: c.isvisable ?? true,
        displayindex: c.displayindex ?? 0
      }));
    }
  } catch { viewConfig.value = []; }
}
async function loadViewData() {
  if (!currentNode.value) return;
  viewLoading.value = true;
  try {
    const r = await http.get<any>("/api/PDDIROBJVIEW", { params: { pddirId: currentNode.value.id, page: viewPage.value, pageSize: viewPageSize.value } });
    if (r.code === 200) { viewData.value = (r.data.items||[]).map(toCamelKeys); viewTotal.value = r.data.total; }
  } finally { viewLoading.value = false; }
}
function onNodeClick(data: any) { currentNode.value = data; viewPage.value = 1; loadViewData(); }

// 树节点操作
function handleTreeAdd(parent: any) {
  editId.value = 0;
  Object.assign(form, { ...initForm(), pId: parent.id });
  dialogVisible.value = true;
}
async function handleTreeEdit(data: any) {
  const r = await http.get<any>(`/api/PDDIR/${data.id}`);
  if (r.code === 200) {
    editId.value = r.data.id;
    Object.assign(form, r.data);
    dialogVisible.value = true;
  }
}
async function handleTreeDelete(data: any) {
  await ElMessageBox.confirm(`确定删除目录 "${data.dirName}" 及其子目录?`, "删除确认", { type: "warning" });
  // 递归删除子节点
  const delIds: number[] = [];
  const collectIds = (items: any[], pid: number) => {
    items.filter(x => x.pId === pid).forEach(x => { delIds.push(x.id); collectIds(items, x.id); });
  };
  const allR = await http.get<any>("/api/PDDIR?pageSize=9999");
  if (allR.code === 200) {
    delIds.push(data.id);
    collectIds(allR.data.items||[], data.id);
    for (const id of delIds) await http.request("delete", `/api/PDDIR/${id}`);
  }
  ElMessage.success("删除成功");
  loadTree();
}

async function loadAusr() {
  const r = await http.get<any>("/api/AUSR?pageSize=9999");
  if (r.code === 200) {
    ausrList.value = r.data.items || [];
    const m: Record<string,string> = {};
    ausrList.value.forEach((u:any) => m[u.account] = u.accountName || u.account);
    ausrMap.value = m;
  }
}
async function loadState() {
  const r = await http.get<any>("/api/ADIC", { params: { pageSize: 500, dicClass: "生命周期状态" } });
  if (r.code === 200) {
    const m: Record<string,string> = {};
    (r.data.items || []).forEach((d: any) => m[d.dicCode] = d.dicName);
    stateMap.value = m;
  }
}
async function loadDdcl() {
  const r = await http.get<any>("/api/DDCL", { params: { pageSize: 999 } });
  if (r.code === 200) {
    const m: Record<string,string> = {};
    (r.data.items || []).forEach((d: any) => m[d.fileClassCode] = d.fileClassName);
    ddclNameMap.value = m;
  }
}
async function loadPartClass() {
  const r = await http.get<any>("/api/ADIC", { params: { pageSize: 500, dicClass: "零部件分类" } });
  if (r.code === 200) {
    const m: Record<string,string> = {};
    (r.data.items || []).forEach((d: any) => m[d.dicCode] = d.dicName);
    partClassMap.value = m;
  }
}

// 编辑弹窗 — ACLN 驱动，与产品库列表一致
const dialogVisible = ref(false); const editId = ref(0); const submitLoading = ref(false);
const formRef = ref<FormInstance>();
const editFields = ref<any[]>([]);
const dateFields = new Set(["createDate","updateDate","CreateDate","UpdateDate"]);
function isDateCol(n: string) { return dateFields.has(n); }
const initForm = (): any => ({ dirCode:"", dirName:"", description:"", pId:0, folderType:"PDM_FOLDERTYPE7", owner:currentAccount, isSystem:false, remark:"" });
const form = reactive<any>(initForm());

function editRules(f: any) { return f.isnotnull ? [{ required: true, message: f.chname+"不能为空", trigger: "blur" }] : []; }
async function loadEditFields() {
  const r = await http.get<any>("/api/PDDIR/table-config");
  if (r.code === 200) {
    editFields.value = (r.data.columns||[]).filter((c: any) => !c.isreadonly && (c.isvisable || (c.columnname||'').toLowerCase()==='owner'))
      .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0)).map((c: any) => ({
        ...c, columnname: camelName(c.columnname||''), chname: c.chname,
        isreadonly: c.isreadonly, isnotnull: c.isnotnull||c.isNotNull||false
      }));
  }
}
function handleAddFolder() { editId.value = 0; Object.assign(form, { ...initForm(), pId: currentNode.value?.id||0 }); dialogVisible.value = true; }
async function handleEditFolder() {
  if (!currentNode.value) return;
  const r = await http.get<any>(`/api/PDDIR/${currentNode.value.id}`);
  if (r.code === 200) { editId.value = r.data.id; Object.assign(form, toCamelKeys(r.data)); dialogVisible.value = true; }
}
// toCamelKeys 已统一使用 @/utils/camelCase（匹配 .NET 序列化规则）
function resetForm() { formRef.value?.resetFields(); }
async function handleSubmit() {
  const ok = await formRef.value?.validate().catch(() => false); if (!ok) return;
  submitLoading.value = true;
  try {
    const payload: any = {};
    for (const k of Object.keys(form)) payload[k[0]?.toUpperCase()+k.slice(1)] = (form as any)[k];
    const res = editId.value
      ? await http.request<any>("put", `/api/PDDIR/${editId.value}`, { data: payload })
      : await http.request<any>("post", "/api/PDDIR", { data: payload });
    if (res.code === 200) { ElMessage.success(editId.value?"修改成功":"新增成功"); dialogVisible.value = false; loadTree(); }
    else ElMessage.error(res.message);
  } catch (e: any) { ElMessage.error(e?.message||"请求异常"); }
  finally { submitLoading.value = false; }
}

// 列设置 — 参照数据字典页面，直接从 ACLN 查询
const showColSetting = ref(false);
const colSettingData = ref<any[]>([]);
async function loadColSetting() {
  const r = await http.get<any>("/api/ACLN", { params: { pageSize: 500, tableName: "PDDIROBJVIEW" } });
  if (r.code === 200) colSettingData.value = (r.data.items || []).map((c: any) => ({
    ...c,
    columnname: c.columnname || c.columnName || "",
    chname: c.chname || c.chName || "",
    isvisable: c.isvisable ?? true,
    displayindex: c.displayindex ?? 0
  }));
}
async function toggleColVisible(col: any) {
  await http.request("put", `/api/ACLN/${col.id}`, { data: col });
  loadViewConfig(); loadViewData();
}

// 新增文档 — ACLN 驱动 PDDFL + PDDVE
const showDocDialog = ref(false);
const docFormRef = ref<FormInstance>();
const docSubmitLoading = ref(false);
const docFields = ref<any[]>([]);
const verFields = ref<any[]>([]);
const docBoolFields = new Set(["isSystem", "isDefault", "isUse", "checkoutStatus", "isvisible"]);
const docDateFields = new Set(["createDate", "updateDate", "createTime", "updateTime", "releaseDate", "versionDate"]);
const ddclList = ref<any[]>([]);
const selectedFile = ref<File | null>(null);

const docForm = reactive<Record<string, any>>({});

function initDocForm(): Record<string, any> {
  return { owner: currentAccount, creator: currentAccount, checkoutStatus: false };
}

function docRules(f: any) {
  return f.isnotnull || f.isNotNull
    ? [{ required: true, message: (f.chname || f.chName || "") + "不能为空", trigger: "blur" }]
    : [];
}

function isFileField(f: any): boolean {
  const n = (f.columnname || "").toLowerCase();
  return n.includes("file") || n.includes("path") || n.includes("url");
}

function pickFile() {
  (document.getElementById("docFileInput") as HTMLInputElement)?.click();
}

function onFileSelected(e: Event) {
  const input = e.target as HTMLInputElement;
  const file = input.files?.[0];
  if (!file) return;
  // 存储文件对象，用于后续 FormData 上传
  selectedFile.value = file;
  // 完整文件名（含扩展名）填入版本文件路径、文档名称、文档编号
  const fullName = file.name;
  docForm["ver_" + (verFields.value.find(f => isFileField(f))?.columnname || "filePath")] = fullName;
  docForm.fileName = fullName;
  docForm.fileNo = fullName;
  // 重置 input 以便重复选择同一文件（不影响 selectedFile 引用）
  input.value = "";
}

function handleOpenDocDialog() {
  if (!currentNode.value) {
    ElMessage.warning("请先在左侧选择目标目录");
    return;
  }
  showDocDialog.value = true;
}

async function loadDocFields() {
  // 初始化表单默认值（owner/creator/checkoutStatus）
  Object.assign(docForm, initDocForm());
  const [docR, verR, ddclR] = await Promise.all([
    http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "PDDFL" } }),
    http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "PDDVE" } }),
    http.get<any>("/api/DDCL", { params: { pageSize: 999 } })
  ]);
  // 文档分类下拉数据
  if (ddclR.code === 200) ddclList.value = ddclR.data.items || [];
  // PDDFL 字段：排除只读/dirCode，owner 始终显示
  if (docR.code === 200) {
    docFields.value = (docR.data.items || [])
      .filter((c: any) => {
        const cn = ((c.columnname || c.columnName || "").toLowerCase());
        if (cn === "dircode") return false; // 目录代码后端自动填入
        const isReadonly = c.isreadonly || c.isReadonly || false;
        const isVisable = c.isvisable ?? c.isVisable ?? true;
        return !isReadonly && (isVisable || cn === "owner" || cn === "creator");
      })
      .sort((a: any, b: any) => (a.displayindex ?? a.displayIndex ?? 0) - (b.displayindex ?? b.displayIndex ?? 0))
      .map((c: any) => ({
        ...c,
        columnname: ((c.columnname || c.columnName || "")[0]?.toLowerCase() + (c.columnname || c.columnName || "").slice(1)) || "",
        chname: c.chname || c.chName || "",
        isreadonly: c.isreadonly ?? c.isReadonly ?? false,
        isnotnull: c.isnotnull ?? c.isNotNull ?? false,
        defaultvalue: c.defaultvalue ?? c.defaultValue ?? null
      }));
    // 应用 ACLN defaultValue
    docFields.value.forEach(f => {
      if (f.defaultvalue != null && (docForm[f.columnname] === undefined || docForm[f.columnname] === null || docForm[f.columnname] === "")) {
        docForm[f.columnname] = f.defaultvalue;
      }
    });
  }
  // PDDVE 字段
  if (verR.code === 200) {
    verFields.value = (verR.data.items || [])
      .filter((c: any) => {
        const isReadonly = c.isreadonly || c.isReadonly || false;
        const isVisable = c.isvisable ?? c.isVisable ?? true;
        return !isReadonly && isVisable;
      })
      .sort((a: any, b: any) => (a.displayindex ?? a.displayIndex ?? 0) - (b.displayindex ?? b.displayIndex ?? 0))
      .map((c: any) => ({
        ...c,
        columnname: ((c.columnname || c.columnName || "")[0]?.toLowerCase() + (c.columnname || c.columnName || "").slice(1)) || "",
        chname: c.chname || c.chName || "",
        isreadonly: c.isreadonly ?? c.isReadonly ?? false,
        isnotnull: c.isnotnull ?? c.isNotNull ?? false,
        defaultvalue: c.defaultvalue ?? c.defaultValue ?? null
      }));
    // 应用 ACLN defaultValue
    verFields.value.forEach(f => {
      const key = "ver_" + f.columnname;
      if (f.defaultvalue != null && (docForm[key] === undefined || docForm[key] === null || docForm[key] === "")) {
        docForm[key] = f.defaultvalue;
      }
    });
  }
}

function resetDocForm() {
  Object.keys(docForm).forEach(k => delete docForm[k]);
  Object.assign(docForm, initDocForm());
  selectedFile.value = null;
  docFormRef.value?.resetFields();
}

async function handleDocSubmit() {
  const valid = await docFormRef.value?.validate().catch(() => false);
  if (!valid) return;
  docSubmitLoading.value = true;
  try {
    // 保存时应用 ACLN defaultValue（空字段自动填入默认值）
    const applyDefaults = (fields: any[], form: any, prefix = "") => {
      fields.forEach(f => {
        const key = prefix + f.columnname;
        if (f.defaultvalue != null && (form[key] === undefined || form[key] === null || form[key] === "")) {
          form[key] = f.defaultvalue;
        }
      });
    };
    applyDefaults(docFields.value, docForm);
    applyDefaults(verFields.value, docForm, "ver_");
    // 构建 FormData：PDDFL 字段 + 文件 + PDDIRId（一个事务完成 PDDFL+PDDVE+PDDIROBJ）
    const fd = new FormData();
    // PDDFL 文档字段
    for (const f of docFields.value) {
      const val = docForm[f.columnname];
      if (val !== undefined && val !== null && val !== "") {
        fd.append(f.columnname[0]?.toUpperCase() + f.columnname.slice(1), String(val));
      }
    }
    // 目录代码
    if (currentNode.value?.dirCode) {
      fd.append("DirCode", currentNode.value.dirCode);
    }
    // 目录ID（用于 PDDIROBJ 关联）
    if (currentNode.value?.id) {
      fd.append("PDDIRId", String(currentNode.value.id));
    }
    // PDDVE 版本字段
    for (const f of verFields.value) {
      const val = docForm["ver_" + f.columnname];
      if (val !== undefined && val !== null && val !== "") {
        fd.append(f.columnname[0]?.toUpperCase() + f.columnname.slice(1), String(val));
      }
    }
    // 文件二进制
    if (selectedFile.value) {
      fd.append("file", selectedFile.value);
    }
    const res = await http.request<any>("post", "/api/PDDFL/with-file", {
      data: fd,
      headers: { "Content-Type": "multipart/form-data" }
    });
    if (res.code === 200) {
      ElMessage.success("新增文档成功");
      showDocDialog.value = false;
      loadViewData();
    } else {
      ElMessage.error(res.message || "保存失败");
    }
  } catch (e: any) {
    const detail = e?.response?.data?.message || e?.response?.status || e?.message || "网络错误";
    ElMessage.error("保存失败: " + detail);
  } finally {
    docSubmitLoading.value = false;
  }
}

// 新增零部件 — ACLN 驱动 PDMAT + PDMVE（逻辑与新增文档相同）
const showPartDialog = ref(false);
const partFormRef = ref<FormInstance>();
const partSubmitLoading = ref(false);
const partFields = ref<any[]>([]);
const partVerFields = ref<any[]>([]);
const partClassList = ref<any[]>([]);

const partForm = reactive<Record<string, any>>({});

function genPartCode(): string {
  const d = new Date();
  const pad = (n: number, w: number) => String(n).padStart(w, "0");
  return "M" + d.getFullYear() + pad(d.getMonth()+1,2) + pad(d.getDate(),2)
    + pad(d.getHours(),2) + pad(d.getMinutes(),2) + pad(d.getSeconds(),2) + pad(d.getMilliseconds(),3);
}
function initPartForm(): Record<string, any> {
  return { owner: currentAccount, creator: currentAccount, checkoutStatus: false, iCode: genPartCode() };
}

function partRules(f: any) {
  return f.isnotnull || f.isNotNull
    ? [{ required: true, message: (f.chname || f.chName || "") + "不能为空", trigger: "blur" }]
    : [];
}

function handleOpenPartDialog() {
  if (!currentNode.value) { ElMessage.warning("请先在左侧选择目标目录"); return; }
  showPartDialog.value = true;
}

async function loadPartFields() {
  Object.assign(partForm, initPartForm());
  const [matR, mveR, adicR] = await Promise.all([
    http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "PDMAT" } }),
    http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "PDMVE" } }),
    http.get<any>("/api/ADIC", { params: { pageSize: 500, dicClass: "零部件分类" } })
  ]);
  if (adicR.code === 200) partClassList.value = adicR.data.items || [];
  if (matR.code === 200) {
    partFields.value = (matR.data.items || [])
      .filter((c: any) => {
        const cn = ((c.columnname || c.columnName || "").toLowerCase());
        if (cn === "dircode") return false;
        const isReadonly = c.isreadonly || c.isReadonly || false;
        const isVisable = c.isvisable ?? c.isVisable ?? true;
        return !isReadonly && (isVisable || cn === "owner" || cn === "creator");
      })
      .sort((a: any, b: any) => (a.displayindex ?? a.displayIndex ?? 0) - (b.displayindex ?? b.displayIndex ?? 0))
      .map((c: any) => ({
        ...c,
        columnname: ((c.columnname || c.columnName || "")[0]?.toLowerCase() + (c.columnname || c.columnName || "").slice(1)) || "",
        chname: c.chname || c.chName || "",
        isreadonly: c.isreadonly ?? c.isReadonly ?? false,
        isnotnull: c.isnotnull ?? c.isNotNull ?? false,
        defaultvalue: c.defaultvalue ?? c.defaultValue ?? null
      }));
    // 应用 ACLN defaultValue
    partFields.value.forEach(f => {
      if (f.defaultvalue != null && (partForm[f.columnname] === undefined || partForm[f.columnname] === null || partForm[f.columnname] === "")) {
        partForm[f.columnname] = f.defaultvalue;
      }
    });
  }
  if (mveR.code === 200) {
    partVerFields.value = (mveR.data.items || [])
      .filter((c: any) => {
        const isReadonly = c.isreadonly || c.isReadonly || false;
        const isVisable = c.isvisable ?? c.isVisable ?? true;
        return !isReadonly && isVisable;
      })
      .sort((a: any, b: any) => (a.displayindex ?? a.displayIndex ?? 0) - (b.displayindex ?? b.displayIndex ?? 0))
      .map((c: any) => ({
        ...c,
        columnname: ((c.columnname || c.columnName || "")[0]?.toLowerCase() + (c.columnname || c.columnName || "").slice(1)) || "",
        chname: c.chname || c.chName || "",
        isreadonly: c.isreadonly ?? c.isReadonly ?? false,
        isnotnull: c.isnotnull ?? c.isNotNull ?? false,
        defaultvalue: c.defaultvalue ?? c.defaultValue ?? null
      }));
    // 应用 ACLN defaultValue — 版本字段用 ver_ 前缀
    partVerFields.value.forEach(f => {
      const key = "ver_" + f.columnname;
      if (f.defaultvalue != null && (partForm[key] === undefined || partForm[key] === null || partForm[key] === "")) {
        partForm[key] = f.defaultvalue;
      }
    });
  }
}

function resetPartForm() {
  Object.keys(partForm).forEach(k => delete partForm[k]);
  Object.assign(partForm, initPartForm());
  partFormRef.value?.resetFields();
}

async function handlePartSubmit() {
  const valid = await partFormRef.value?.validate().catch(() => false);
  if (!valid) return;
  partSubmitLoading.value = true;
  try {
    // 保存时应用 ACLN defaultValue
    partFields.value.forEach(f => {
      if (f.defaultvalue != null && (partForm[f.columnname] === undefined || partForm[f.columnname] === null || partForm[f.columnname] === "")) {
        partForm[f.columnname] = f.defaultvalue;
      }
    });
    partVerFields.value.forEach(f => {
      const key = "ver_" + f.columnname;
      if (f.defaultvalue != null && (partForm[key] === undefined || partForm[key] === null || partForm[key] === "")) {
        partForm[key] = f.defaultvalue;
      }
    });
    const fd = new FormData();
    for (const f of partFields.value) {
      const val = partForm[f.columnname];
      if (val !== undefined && val !== null && val !== "") {
        fd.append(f.columnname[0]?.toUpperCase() + f.columnname.slice(1), String(val));
      }
    }
    if (currentNode.value?.dirCode) fd.append("DirCode", currentNode.value.dirCode);
    if (currentNode.value?.id) fd.append("PDDIRId", String(currentNode.value.id));
    for (const f of partVerFields.value) {
      const val = partForm["ver_" + f.columnname];
      if (val !== undefined && val !== null && val !== "") {
        fd.append(f.columnname[0]?.toUpperCase() + f.columnname.slice(1), String(val));
      }
    }
    const res = await http.request<any>("post", "/api/PDMAT/with-part", {
      data: fd,
      headers: { "Content-Type": "multipart/form-data" }
    });
    if (res.code === 200) {
      ElMessage.success("新增零部件成功");
      showPartDialog.value = false;
      loadViewData();
    } else {
      ElMessage.error(res.message || "保存失败");
    }
  } catch (e: any) {
    const detail = e?.response?.data?.message || e?.response?.status || e?.message || "网络错误";
    ElMessage.error("保存失败: " + detail);
  } finally {
    partSubmitLoading.value = false;
  }
}

// ====== 选择行 & 工具栏操作 ======
const selectedRows = ref<any[]>([]);
function onSelectionChange(rows: any[]) { selectedRows.value = rows; }
// 前端显示: true=检出 false=检入
const canCheckIn = computed(() => selectedRows.value.length > 0 && selectedRows.value.every(r => r.checkoutStatus));
const canCheckOut = computed(() => selectedRows.value.length > 0 && selectedRows.value.every(r => !r.checkoutStatus));
const canUndoCheckOut = computed(() => selectedRows.value.length > 0 && selectedRows.value.every(r => r.checkoutStatus));

async function handleCheckIn() {
  const req = buildOperationRequest();
  if (!req) return;
  try {
    await ElMessageBox.confirm(`确认检入选中的 ${selectedRows.value.length} 个对象？`, "检入确认", { type: "info" });
  } catch { return; }
  const res = await http.request<any>("post", "/api/PDMOperation/check-in", { data: req });
  if (res.code === 200) { ElMessage.success("检入成功"); loadViewData(); }
  else ElMessage.error(res.message || "检入失败");
}
async function handleCheckOut() {
  const req = buildOperationRequest();
  if (!req) return;
  try {
    await ElMessageBox.confirm(`确认检出选中的 ${selectedRows.value.length} 个对象？`, "检出确认", { type: "info" });
  } catch { return; }
  const res = await http.request<any>("post", "/api/PDMOperation/check-out", { data: req });
  if (res.code === 200) {
    const relatedMsg = res.data?.relatedParts?.length > 0 ? `，连带检出 ${res.data.relatedParts.length} 个关联零部件` : "";
    ElMessage.success("检出成功" + relatedMsg);
    loadViewData();
  } else ElMessage.error(res.message || "检出失败");
}
async function handleUndoCheckOut() {
  const req = buildOperationRequest();
  if (!req) return;
  try {
    await ElMessageBox.confirm(`确认撤销选中的 ${selectedRows.value.length} 个对象的检出状态？`, "撤销检出确认", { type: "warning" });
  } catch { return; }
  const res = await http.request<any>("post", "/api/PDMOperation/cancel-check-out", { data: req });
  if (res.code === 200) { ElMessage.success("撤销检出成功"); loadViewData(); }
  else ElMessage.error(res.message || "撤销检出失败");
}
function buildOperationRequest() {
  if (selectedRows.value.length === 0) { ElMessage.warning("请先勾选行项目"); return null; }
  const ddfLIDS: number[] = [], dmatPIDS: number[] = [];
  selectedRows.value.forEach(r => {
    if (r.objectClass === "PDDFL") ddfLIDS.push(r.objectId);
    else if (r.objectClass === "PDMAT") dmatPIDS.push(r.objectId);
  });
  return { ddfLIDS, dmatPIDS, operationDesc: "" };
}

// ====== 添加现有对象 ======
const showAddExistingDialog = ref(false);
const addExistingType = ref("");
const addExistingList = ref<any[]>([]);
const addExistingColumns = ref<any[]>([]);
const addExistingPickedList = ref<any[]>([]);

function handleAddExisting(type: string) {
  addExistingType.value = type;
  addExistingPickedList.value = [];
  showAddExistingDialog.value = true;
}
function onAddExistingSelect(rows: any[]) { addExistingPickedList.value = rows; }
async function loadAddExistingList() {
  const selTable = addExistingType.value;
  try {
    const [cfgR, listR] = await Promise.all([
      http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: selTable } }),
      http.get<any>(`/api/${selTable}`, { params: { pageSize: 500 } })
    ]);
    if (cfgR.code === 200) {
      addExistingColumns.value = (cfgR.data.items||[])
        .filter((c:any) => c.isvisable)
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({ ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"" }));
    }
    if (listR.code === 200) {
      let items = (listR.data.items||[]).map(toCamelKeys);
      const existingIds = new Set(viewData.value.map(r => r.objectId));
      items = items.filter((x:any) => !existingIds.has(x.id));
      addExistingList.value = items;
    }
  } catch { addExistingList.value = []; }
}
async function confirmAddExisting() {
  if (addExistingPickedList.value.length === 0 || !currentNode.value) return;
  let added = 0;
  for (const row of addExistingPickedList.value) {
    try {
      const verTable = addExistingType.value === "PDMAT" ? "PDMVE" : "PDDVE";
      const verParam = addExistingType.value === "PDMAT" ? "pdmatId" : "pddflId";
      const verR = await http.get<any>(`/api/${verTable}`, { params: { [verParam]: row.id, pageSize: 1 } });
      const latestVer = (verR.code === 200 && verR.data?.items?.length > 0) ? verR.data.items[0].version||verR.data.items[0].Version : "A1.0";
      const obj: any = { PDDIRId: currentNode.value.id, ObjectClass: addExistingType.value, ObjectId: row.id, ObjectVersion: latestVer };
      const res = await http.request<any>("post", "/api/PDDIROBJ", { data: obj });
      if (res.code === 200) added++;
    } catch { /* continue */ }
  }
  ElMessage.success(`成功添加 ${added} 个对象`);
  showAddExistingDialog.value = false;
  loadViewData();
}

// ====== 移除选中对象（删除 PDDIROBJ 关联，不删原始对象） ======
async function handleRemoveSelected() {
  if (selectedRows.value.length === 0) return;
  try {
    await ElMessageBox.confirm(
      `确定移除选中的 ${selectedRows.value.length} 个对象吗？仅删除目录关联，不删除原始数据。`,
      "移除确认", { type: "warning" }
    );
  } catch { return; }
  for (const row of selectedRows.value) {
    try {
      // 通过 PDDIROBJ 查询找到关联记录 ID
      const r = await http.get<any>("/api/PDDIROBJ", {
        params: { objectId: row.objectId, objectClass: row.objectClass, pageSize: 1 }
      });
      if (r.code === 200 && r.data?.items?.length > 0) {
        const item = r.data.items[0];
        // 前端二次校验：仅删除匹配当前对象的记录
        if (String(item.objectId||item.ObjectId) === String(row.objectId)) {
          await http.request("delete", `/api/PDDIROBJ/${item.id}`);
        }
      }
    } catch { /* continue */ }
  }
  ElMessage.success("移除成功");
  loadViewData();
}

async function handleDeleteObject(row: any) {
  try {
    await ElMessageBox.confirm(
      `确定删除${objectClassMap[row.objectClass]||'对象'}"${row.objectName||row.objectCode}"吗？此操作不可恢复。`,
      "删除确认", { type: "warning", confirmButtonText: "确定删除", cancelButtonText: "取消" }
    );
  } catch { return; }

  const objId = row.objectId;
  const objClass = row.objectClass;
  const objVer = row.objectVersion;

  // 1. 检查 PDBOM 表中是否有引用
  try {
    const bomR = await http.get<any>("/api/PDBOM", {
      params: { objectId: String(objId), objectClass: objClass, pageSize: 1 }
    });
    if (bomR.code === 200 && (bomR.data?.total || 0) > 0) {
      ElMessage.warning("该对象在BOM产品结构中被引用，不能删除");
      return;
    }
  } catch { /* 接口异常继续检查 */ }

  // 2. 检查 PDPTD 表中是否有引用
  try {
    const isPart = objClass === "PDMAT";
    const pdptdParams: any = { pageSize: 1 };
    if (isPart) {
      pdptdParams.pdmatId = objId;
      if (objVer) pdptdParams.pdmatVersion = objVer;
    } else {
      pdptdParams.pddflId = objId;
      if (objVer) pdptdParams.pddflVersion = objVer;
    }
    const pdptdR = await http.get<any>("/api/PDPTD", { params: pdptdParams });
    if (pdptdR.code === 200 && (pdptdR.data?.total || 0) > 0) {
      ElMessage.warning("该对象在关联对象中被引用，不能删除");
      return;
    }
  } catch { /* 接口异常继续 */ }

  // 3. 执行删除
  const mainTable = objClass === "PDMAT" ? "PDMAT" : "PDDFL";
  const verTable = objClass === "PDMAT" ? "PDMVE" : "PDDVE";
  try {
    // 删除版本表记录
    const verParam = objClass === "PDMAT" ? "pdmatId" : "pddflId";
    const verR = await http.get<any>(`/api/${verTable}`, { params: { [verParam]: objId, pageSize: 999 } });
    if (verR.code === 200) {
      for (const v of (verR.data.items || [])) {
        await http.request("delete", `/api/${verTable}/${v.id}`);
      }
    }
    // 删除 PDDIROBJ 关联记录（前端二次校验：仅删除匹配当前对象的记录）
    const objR = await http.get<any>("/api/PDDIROBJ", { params: { objectId: objId, objectClass: objClass, pageSize: 999 } });
    if (objR.code === 200) {
      for (const o of (objR.data.items || [])) {
        if (String(o.objectId||o.ObjectId) !== String(objId)) continue; // 安全兜底
        await http.request("delete", `/api/PDDIROBJ/${o.id}`);
      }
    }
    // 删除 PDMATH 附件
    const athR = await http.get<any>("/api/PDMATH", { params: { athClass: objClass, objectId: objId, pageSize: 999 } });
    if (athR.code === 200) {
      for (const a of (athR.data.items || [])) {
        await http.request("delete", `/api/PDMATH/${a.id}`);
      }
    }
    // 删除主表记录
    const mainR = await http.request<any>("delete", `/api/${mainTable}/${objId}`);
    if (mainR.code === 200) {
      ElMessage.success("删除成功");
      loadViewData();
    } else {
      ElMessage.error(mainR.message || "删除失败");
    }
  } catch (e: any) {
    ElMessage.error(e?.message || "删除异常");
  }
}

function handleDetail(row: any) {
  router.push({
    path: "/product/object-detail",
    query: {
      objectId: row.objectId,
      objectClass: row.objectClass,
      objectVersion: row.objectVersion,
      objectName: row.objectName || row.objectCode || "",
      objectCode: row.objectCode || ""
    }
  });
}

onMounted(() => {
  loadTree(); loadViewConfig(); loadAusr(); loadState(); loadDdcl(); loadPartClass();
  // 设置路由 keepAlive，确保标签切换时组件被缓存
  // 关键：路由 name + 标签 name + cachePageList + defineOptions name 必须一致
  const currentRoute = router.currentRoute.value;
  currentRoute.name = "ProductLibraryDetail";
  currentRoute.meta.keepAlive = true;
  handleAliveRoute({ name: "ProductLibraryDetail" } as any, "add");
  // hidden:true 阻止侧边栏自动加标签，手动 push
  const tagStore = useMultiTagsStoreHook();
  if (!tagStore.multiTags.some((t: any) => t.path === currentRoute.path)) {
    const dirName = (currentRoute.query.dirName as string) || "";
    tagStore.handleTags("push", {
      path: currentRoute.path,
      query: currentRoute.query,
      name: "ProductLibraryDetail",
      meta: { ...currentRoute.meta, title: dirName || "产品库详情", keepAlive: true }
    });
  }
});

// 标签页重新激活时刷新数据
onActivated(async () => {
  if (!currentNode.value) {
    await loadTree();
  } else {
    await loadViewData();
  }
});
</script>

<style scoped>
.detail-container { display: flex; gap: 16px; padding: 16px; height: calc(100vh - 100px); }
.left-panel { width: 260px; min-width: 260px; overflow: auto; }
.right-panel { flex: 1; overflow: auto; }
.tree-card { height: 100%; }
.tree-card :deep(.el-card__body) { overflow: auto; max-height: calc(100% - 60px); padding: 12px; }
.search-input :deep(.el-input__inner) { font-size: 15px; }
.tree-node-wrapper { display: flex; align-items: center; justify-content: space-between; width: 100%; }
.tree-node { display: flex; align-items: center; font-size: 14px; flex: 1; min-width: 0; }
.tree-actions { flex-shrink: 0; margin-left: 4px; }
.mb-2 { margin-bottom: 8px; }
.mb-4 { margin-bottom: 16px; }
.ml-2 { margin-left: 8px; }
.flex { display: flex; }
.justify-between { justify-content: space-between; }
.items-center { align-items: center; }
.gap-2 { gap: 8px; }
.text-base { font-size: 16px; }
.font-medium { font-weight: 500; }
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
.pick-file-btn{flex-shrink:0;padding:5px 12px;font-size:13px}
</style>
