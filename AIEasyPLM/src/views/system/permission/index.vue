<template>
  <div class="perm-page">
    <!-- Left: User/Role tree -->
    <div class="perm-left">
      <div class="left-header">
        <el-radio-group v-model="treeMode" size="small" @change="onTreeModeChange">
          <el-radio-button value="user">用户</el-radio-button>
          <el-radio-button value="role">角色</el-radio-button>
        </el-radio-group>
        <el-input v-model="treeFilter" placeholder="搜索..." size="small" clearable class="mt-2" />
      </div>
      <el-tree
        ref="treeRef"
        :data="treeData" :props="{ children: 'children', label: 'label' }"
        :filter-node-method="filterNode" node-key="key" highlight-current default-expand-all
        @node-click="onNodeClick"
      >
        <template #default="{ data }">
          <span class="tree-node">
            <span>{{ data.label }}</span>
            <el-tag v-if="data.isUser===true" size="small" type="info" class="ml-1">用户</el-tag>
            <el-tag v-else-if="data.isUser===false" size="small" type="warning" class="ml-1">角色</el-tag>
          </span>
        </template>
      </el-tree>
    </div>

    <!-- Right: Tab control -->
    <div class="perm-right">
      <div class="right-toolbar">
        <div class="flex items-center gap-2">
          <span v-if="selectedAccount" class="font-medium">{{ selectedLabel }}</span>
          <el-tag v-if="changedCount>0" type="warning" size="small">已修改 {{ changedCount }} 项</el-tag>
        </div>
        <div class="flex gap-2">
          <el-button size="small" @click="checkAll(true)">全选</el-button>
          <el-button size="small" @click="checkAll(false)">全不选</el-button>
          <el-button type="primary" size="small" :disabled="changedCount===0" :loading="saving" @click="handleSave">保存</el-button>
          <el-button size="small" :disabled="changedCount===0" @click="handleUndo">撤销</el-button>
        </div>
      </div>

      <div v-if="!selectedAccount" class="empty-hint">← 请选择用户或角色</div>
      <div v-else-if="authTypes.length===0" class="empty-hint">无权限定义数据，请先执行 auth_init.sql 初始化 AUTH 表</div>

      <el-tabs v-else v-model="activeTab" class="perm-tabs" @tab-change="onTabChange">
        <!-- 菜单标签 -->
        <el-tab-pane label="菜单" name="menu">
          <div class="matrix-wrap">
            <el-table :data="menuRowsFiltered" border stripe size="small" :span-method="spanMethod" row-key="menuName" height="100%">
              <el-table-column prop="module" label="主菜单" width="100">
                <template #default="{ row }"><span class="row-clickable" @click="toggleRow(row)" title="点击切换整行">{{ row.module }}</span></template>
              </el-table-column>
              <el-table-column prop="menuTitle" label="子菜单" width="130" show-overflow-tooltip>
                <template #default="{ row }"><span class="row-clickable" @click="toggleRow(row)" title="点击切换整行">{{ row.menuTitle }}</span></template>
              </el-table-column>
              <el-table-column v-for="at in authTypes" :key="at.code" :label="at.name" width="85" align="center">
                <template #header>
                  <span class="col-clickable" @click="toggleCol(at.code)" :title="'点击切换整列 ' + at.name">{{ at.name }}</span>
                </template>
                <template #default="{ row }">
                  <div v-if="row.authCodes[at.code]" class="cell-wrap">
                    <el-checkbox
                      :model-value="getChecked(row.authCodes[at.code])"
                      :class="{ changed: isChanged(row.authCodes[at.code]) }"
                      @change="togglePerm(row.authCodes[at.code])"
                    />
                    <span v-if="getChecked(row.authCodes[at.code])" class="time-icon" @click.stop="openTimeDialog(row.authCodes[at.code])" title="设置时间范围">⏰</span>
                  </div>
                  <span v-else class="na-cell">-</span>
                </template>
              </el-table-column>
            </el-table>
          </div>
        </el-tab-pane>

        <!-- 文件夹标签：树形表格 -->
        <el-tab-pane label="文件夹" name="folder">
          <div class="matrix-wrap">
            <el-table :data="folderTreeData" border stripe size="small" row-key="rowId" default-expand-all height="100%">
              <el-table-column prop="name" label="文件夹" width="200" show-overflow-tooltip>
                <template #default="{ row: frow }"><span class="row-clickable" @click="toggleFolderRow(frow)" title="点击切换整行">{{ frow.name }}</span></template>
              </el-table-column>
              <el-table-column v-for="at in authTypes" :key="at.code" width="85" align="center">
                <template #header>
                  <span class="col-clickable" @click="toggleFolderCol(at.code)" :title="'点击切换整列 ' + at.name">{{ at.name }}</span>
                </template>
                <template #default="{ row: frow }">
                  <div v-if="frow.rowId==='root' || frow.folderId" class="cell-wrap">
                    <el-checkbox
                      :model-value="getFolderChecked(frow.rowId, at.code)"
                      :class="{ changed: isFolderChanged(frow.rowId, at.code) }"
                      @change="toggleFolderPerm(frow.rowId, at.code, frow.folderId)"
                    />
                    <span v-if="getFolderChecked(frow.rowId, at.code)" class="time-icon" @click.stop="openFolderTimeDialog(frow.rowId, at.code)" title="设置时间范围">⏰</span>
                  </div>
                  <span v-else class="na-cell">-</span>
                </template>
              </el-table-column>
            </el-table>
          </div>
        </el-tab-pane>
      </el-tabs>
    </div>

    <!-- 时间范围编辑弹窗 -->
    <el-dialog v-model="timeDialogVisible" title="设置权限时间范围" width="400px">
      <el-form :model="timeForm" label-width="80px">
        <el-form-item label="开始时间">
          <el-date-picker v-model="timeForm.start" type="datetime" value-format="YYYY-MM-DD HH:mm:ss" placeholder="不限" style="width:100%" />
        </el-form-item>
        <el-form-item label="结束时间">
          <el-date-picker v-model="timeForm.end" type="datetime" value-format="YYYY-MM-DD HH:mm:ss" placeholder="不限" style="width:100%" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="timeDialogVisible=false">取消</el-button>
        <el-button type="primary" @click="saveTimeDialog">确定</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "PermissionSetting" });
import { ref, reactive, computed, onMounted, watch } from "vue";
import { ElMessage } from "element-plus";
import { http } from "@/utils/http";
import { getAllAuth, getValues, batchSave, type AuthDto } from "@/api/authperm";

// === Left Tree ===
const treeMode = ref("user");
const treeFilter = ref("");
const treeRef = ref<any>();
const treeData = ref<any[]>([]);
const selectedAccount = ref("");
const selectedLabel = ref("");
const isUserMode = ref(true);
watch(treeFilter, (v) => treeRef.value?.filter(v));
function filterNode(value: string, data: any) { if (!value) return true; return (data.label || '').toLowerCase().includes(value.toLowerCase()); }

async function loadTree() {
  const [ausrR, arolR] = await Promise.all([
    http.get<any>("/api/AUSR?pageSize=9999"),
    http.get<any>("/api/AROL?pageSize=9999"),
  ]);
  const users = ausrR.code === 200 ? (ausrR.data.items || []) : [];
  const roles = arolR.code === 200 ? (arolR.data.items || []) : [];
  treeData.value = [
    { label: `用户 (${users.length})`, key: 'group-user', isUser: true,
      children: users.map((u: any) => ({ label: `${u.accountName || u.account} [${u.account}]`, key: `u:${u.account}`, account: u.account, isUser: true })) },
    { label: `角色 (${roles.length})`, key: 'group-role', isUser: false,
      children: roles.map((r: any) => ({ label: `${r.roleName || r.roleCode} [${r.roleCode}]`, key: `r:${r.roleCode}`, account: r.roleCode, isUser: false })) },
  ];
}
function onTreeModeChange() {}
function onNodeClick(data: any) {
  if (!data.account) return;
  selectedAccount.value = data.account; selectedLabel.value = data.label; isUserMode.value = data.isUser === true;
  loadPermissions();
}

// === Tabs ===
const activeTab = ref("menu");
function onTabChange(tab: any) { if (selectedAccount.value && tab === 'folder') loadPermissions(); }

// === Permission Matrix ===
const allAuth = ref<AuthDto[]>([]);
const authTypes = ref<{ code: string; name: string }[]>([]);
const checkedMap = reactive<Record<string, boolean>>({});
const changedMap = reactive<Record<string, boolean>>({});
const timeMap = reactive<Record<string, { start?: string; end?: string }>>({});   // 未保存的时间变更
const dbTimeMap = reactive<Record<string, { start?: string; end?: string }>>({});  // 从DB加载的时间（不触发变更计数）
const saving = ref(false);
// 时间编辑弹窗
const timeDialogVisible = ref(false);
const timeDialogKey = ref('');
const timeForm = reactive({ start: '', end: '' });

interface MenuRow { module: string; menuName: string; menuTitle: string; authCodes: Record<string, string>; isFolder?: boolean }
const menuRows = ref<MenuRow[]>([]);
const menuRowsFiltered = computed(() => menuRows.value.filter(r => !r.isFolder));

function calcSpans(): number[] {
  const rows = menuRowsFiltered.value;
  const spans: number[] = new Array(rows.length).fill(0);
  let i = 0;
  while (i < rows.length) { let j = i; while (j < rows.length && rows[j].module === rows[i].module) j++; spans[i] = j - i; for (let k = i + 1; k < j; k++) spans[k] = 0; i = j; }
  return spans;
}
function spanMethod({ row, column, rowIndex, columnIndex }: any) {
  if (columnIndex === 0) { const s = calcSpans(); return { rowspan: s[rowIndex], colspan: 1 }; }
}

async function loadAllAuth() {
  const res = await getAllAuth();
  if (res.code !== 200) return;
  allAuth.value = res.data || [];

  // 权限列顺序：ADIC(权限类型) order by linesNo, dicCode
  const adicR = await http.get<any>("/api/ADIC?pageSize=500&dicClass=权限类型");
  const adicList: any[] = (adicR.code === 200 && adicR.data?.items) ? adicR.data.items : [];
  adicList.sort((a: any, b: any) => { const na = parseInt(a.linesNo) || 0, nb = parseInt(b.linesNo) || 0; if (na !== nb) return na - nb; return (a.dicCode || '').localeCompare(b.dicCode || ''); });
  const atMap = new Map<string, string>();
  for (const a of allAuth.value) { if (a.authType && !atMap.has(a.authType)) atMap.set(a.authType, a.authName?.replace(/.*_/, '') || a.authType); }
  authTypes.value = adicList.filter((d: any) => atMap.has(d.dicCode)).map((d: any) => ({ code: d.dicCode, name: d.dicName || d.dicCode }));
  for (const [code, name] of atMap) { if (!authTypes.value.find(t => t.code === code)) authTypes.value.push({ code, name }); }

  // Menu rows
  const moduleMap: Record<string, string> = {
    Welcome: '首页', TaskList: '我的工作', MyWorkSpace: '我的工作',
    ProductLibrary: '产品管理', ProductSelfMade: '产品管理', ProductStandard: '产品管理',
    ProductGeneral: '产品管理', ProductEnterprise: '产品管理', ProductStorage: '产品管理',
    ProductFlow: '产品管理', ProductRelease: '产品管理',
    ProjectList: '项目管理', ProjectTaskStats: '项目管理',
    DataDict: '基础数据', DataDept: '基础数据', DataEmployee: '基础数据',
    DataDocType: '基础数据', DataDocCategory: '基础数据', DataFileAttr: '基础数据',
    UserManagement: '系统管理', FormSetting: '系统管理', RoleManagement: '系统管理',
    PermissionSetting: '系统管理', FlowTemplate: '系统管理',
    SysParam: '系统管理', AuditLog: '系统管理', ChangePwd: '系统管理',
  };
  const menuMap = new Map<string, MenuRow>();
  for (const a of allAuth.value) {
    if (!a.menuName) continue;
    if (!menuMap.has(a.menuName)) {
      menuMap.set(a.menuName, { module: moduleMap[a.menuName] || '其他', menuName: a.menuName, menuTitle: a.authName?.replace(/_.*$/, '') || a.menuName, authCodes: {}, isFolder: a.menuName === 'PDDIR' });
    }
    if (a.authType) {
      menuMap.get(a.menuName)!.authCodes[a.authType] = a.authCode;
      const t = a.authName?.replace(/_.*$/, '') || a.menuName;
      if (menuMap.get(a.menuName)!.menuTitle === a.menuName) menuMap.get(a.menuName)!.menuTitle = t;
    }
  }
  menuRows.value = Array.from(menuMap.values()).sort((a, b) => a.module.localeCompare(b.module) || a.menuName.localeCompare(b.menuName));
}

// === Check/toggle logic ===
function getChecked(authCode: string): boolean { if (authCode in changedMap) return changedMap[authCode]; return !!checkedMap[authCode]; }
function isChanged(authCode: string): boolean { return authCode in changedMap; }
const changedCount = computed(() => Object.keys(changedMap).length + Object.keys(timeMap).filter(k => !(k in changedMap)).length);

function togglePerm(authCode: string) {
  const original = !!checkedMap[authCode];
  const current = authCode in changedMap ? changedMap[authCode] : original;
  const next = !current;
  if (next === original) delete changedMap[authCode]; else changedMap[authCode] = next;
}

function checkAll(val: boolean) {
  if (activeTab.value === 'folder') {
    const keys: string[] = [];
    for (const row of folderTreeData.value) collectFolderKeys(row, '', keys);
    keys.forEach(k => {
      if (!k) return;
      const original = !!checkedMap[k];
      if (val !== original) changedMap[k] = val; else delete changedMap[k];
    });
    // 重新收集每列
    const allKeys = new Set<string>();
    for (const row of folderTreeData.value) {
      for (const at of authTypes.value) {
        if (row.rowId) allKeys.add(getFolderKey(row.rowId, at.code));
        if (row.children) row.children.forEach((c: any) => collectFolderKeys(c, at.code, []));
      }
    }
    // simpler: collect all keys for all rows and columns
    const fKeys: string[] = [];
    function walk(node: any) {
      for (const at of authTypes.value) fKeys.push(getFolderKey(node.rowId, at.code));
      if (node.children) node.children.forEach(walk);
    }
    for (const row of folderTreeData.value) walk(row);
    fKeys.forEach(k => {
      const original = !!checkedMap[k];
      if (val !== original) changedMap[k] = val; else delete changedMap[k];
    });
  } else {
    for (const row of menuRowsFiltered.value) {
      for (const at of authTypes.value) {
        const code = row.authCodes[at.code]; if (!code) continue;
        const original = !!checkedMap[code];
        if (val !== original) changedMap[code] = val; else delete changedMap[code];
      }
    }
  }
}
function handleUndo() {
  Object.keys(changedMap).forEach(k => delete changedMap[k]);
  Object.keys(timeMap).forEach(k => delete timeMap[k]);
}

// 点击行名切换整行
function toggleRow(row: MenuRow) {
  const authCodes = Object.values(row.authCodes).filter(Boolean);
  if (authCodes.length === 0) return;
  const allChecked = authCodes.every(c => getChecked(c));
  authCodes.forEach(c => {
    const original = !!checkedMap[c];
    if (!allChecked !== original) changedMap[c] = !allChecked;
    else delete changedMap[c];
  });
}

// 点击列头切换整列
function toggleCol(authType: string) {
  const codes: string[] = [];
  for (const row of menuRowsFiltered.value) {
    const c = row.authCodes[authType];
    if (c) codes.push(c);
  }
  if (codes.length === 0) return;
  const allChecked = codes.every(c => getChecked(c));
  codes.forEach(c => {
    const original = !!checkedMap[c];
    if (!allChecked !== original) changedMap[c] = !allChecked;
    else delete changedMap[c];
  });
}

// 文件夹标签：行/列切换
function toggleFolderRow(frow: any) {
  const authTypesList = authTypes.value.map(a => a.code);
  const states = authTypesList.map(at => getFolderChecked(frow.rowId, at));
  const allChecked = states.every(Boolean);
  authTypesList.forEach(at => {
    const key = getFolderKey(frow.rowId, at);
    const original = !!checkedMap[key];
    if (!allChecked !== original) changedMap[key] = !allChecked;
    else delete changedMap[key];
  });
}

function getFolderKey(rowId: string, authType: string): string {
  const code = folderTreeData.value[0]?.authCodes?.[authType] || `FolderAuthority_${authType}`;
  const obj = rowId === 'root' ? null : rowId.replace('dir-', '');
  return rowId === 'root' ? code : `f:${code}|${obj}|PDDIR`;
}

function toggleFolderCol(authType: string) {
  const keys: string[] = [];
  for (const row of folderTreeData.value) {
    collectFolderKeys(row, authType, keys);
  }
  if (keys.length === 0) return;
  const allChecked = keys.every(k => getChecked(k));
  keys.forEach(k => {
    const original = !!checkedMap[k];
    if (!allChecked !== original) changedMap[k] = !allChecked;
    else delete changedMap[k];
  });
}

function collectFolderKeys(node: any, authType: string, out: string[]) {
  if (node.rowId) out.push(getFolderKey(node.rowId, authType));
  if (node.children) node.children.forEach((c: any) => collectFolderKeys(c, authType, out));
}

// === 时间范围编辑 ===
function getKeyForRow(rowId: string, atCode: string, isFolder: boolean): string {
  if (!isFolder) return ''; // unused for menu tab
  return ''; // placeholder
}

function openTimeDialog(authCode: string) {
  timeDialogKey.value = authCode;
  const t = timeMap[authCode] || dbTimeMap[authCode];
  timeForm.start = t?.start || '';
  timeForm.end = t?.end || '';
  timeDialogVisible.value = true;
}

function openFolderTimeDialog(rowId: string, authType: string) {
  const code = folderTreeData.value[0]?.authCodes?.[authType] || `FolderAuthority_${authType}`;
  const obj = rowId === 'root' ? null : rowId.replace('dir-', '');
  timeDialogKey.value = rowId === 'root' ? code : `f:${code}|${obj}|PDDIR`;
  const t = timeMap[timeDialogKey.value] || dbTimeMap[timeDialogKey.value];
  timeForm.start = t?.start || '';
  timeForm.end = t?.end || '';
  timeDialogVisible.value = true;
}

function saveTimeDialog() {
  if (timeForm.start || timeForm.end) {
    timeMap[timeDialogKey.value] = { start: timeForm.start || undefined, end: timeForm.end || undefined };
  } else {
    delete timeMap[timeDialogKey.value];
  }
  timeDialogVisible.value = false;
}

async function handleSave() {
  if (changedCount.value === 0) return;
  saving.value = true;
  try {
    const add: any[] = [], remove: any[] = [];
    for (const [code, val] of Object.entries(changedMap)) {
      const item: any = { code, obj: null, objClass: null };
      if (code.startsWith('f:')) { const parts = code.replace('f:', '').split('|'); item.code = parts[0]; item.obj = parts[1]; item.objClass = parts[2]; }
      if (timeMap[code]) { item.start = timeMap[code].start; item.end = timeMap[code].end; }
      if (val) add.push(item); else remove.push(item);
    }
    // 只改了时间没改勾选状态的项
    for (const [code, t] of Object.entries(timeMap)) {
      if (code in changedMap) continue;
      const item: any = { code, obj: null, objClass: null };
      if (code.startsWith('f:')) { const parts = code.replace('f:', '').split('|'); item.code = parts[0]; item.obj = parts[1]; item.objClass = parts[2]; }
      item.start = t.start; item.end = t.end;
      add.push(item);
    }
    const res = await batchSave({ account: selectedAccount.value, isUser: isUserMode.value, add, remove });
    if (res.code === 200) {
      for (const item of add) { const key = item.obj ? `f:${item.code}|${item.obj}|${item.objClass}` : item.code; checkedMap[key] = true; }
      for (const item of remove) { const key = item.obj ? `f:${item.code}|${item.obj}|${item.objClass}` : item.code; delete checkedMap[key]; }
      Object.keys(changedMap).forEach(k => delete changedMap[k]);
      Object.keys(timeMap).forEach(k => delete timeMap[k]);
      ElMessage.success("保存成功");
    } else ElMessage.error(res.message);
  } finally { saving.value = false; }
}

async function loadPermissions() {
  if (!selectedAccount.value) return;
  Object.keys(checkedMap).forEach(k => delete checkedMap[k]);
  Object.keys(changedMap).forEach(k => delete changedMap[k]);
  Object.keys(timeMap).forEach(k => delete timeMap[k]);
  Object.keys(dbTimeMap).forEach(k => delete dbTimeMap[k]);
  const res = await getValues(selectedAccount.value, isUserMode.value);
  if (res.code === 200) {
    for (const v of res.data || []) {
      const key = v.authObj ? `f:${v.authCode}|${v.authObj}|${v.authObjClass||''}` : v.authCode;
      checkedMap[key] = true;
      if (v.startTime || v.endTime) dbTimeMap[key] = { start: v.startTime, end: v.endTime };
    }
  }
}

// === Folder tab: tree table ===
interface FolderRow {
  rowId: string;
  name: string;
  folderId?: number;
  authCodes?: Record<string, string>;  // authType → AuthCode (only for nodes with checkboxes)
  children?: FolderRow[];
}
const folderTreeData = ref<FolderRow[]>([]);

function buildPddirRows(list: any[]): FolderRow[] {
  const map = new Map<number, FolderRow>();
  const roots: FolderRow[] = [];
  for (const d of list) {
    const row: FolderRow = { rowId: `dir-${d.id}`, name: d.dirName || d.dirCode, folderId: d.id };
    map.set(d.id, row);
  }
  for (const d of list) {
    const row = map.get(d.id)!;
    row.children = row.children || [];
    if (d.pId && map.has(d.pId)) {
      map.get(d.pId)!.children = map.get(d.pId)!.children || [];
      map.get(d.pId)!.children!.push(row);
    } else {
      roots.push(row);
    }
  }
  return roots;
}

async function loadPddir() {
  const r = await http.get<any>("/api/PDDIR?pageSize=9999");
  if (r.code === 200) {
    const items = r.data.items || [];
    const pddirRoots = buildPddirRows(items);
    // 第一行：文件夹权限（root），提供 authCodes
    const rootAuthCodes: Record<string, string> = {};
    for (const at of authTypes.value) {
      rootAuthCodes[at.code] = `FolderAuthority_${at.code}`;
    }
    folderTreeData.value = [{
      rowId: 'root', name: '文件夹权限', authCodes: rootAuthCodes,
      children: pddirRoots,
    }];
  }
}

function getFolderChecked(rowId: string, authType: string): boolean {
  const code = folderTreeData.value[0]?.authCodes?.[authType] || `FolderAuthority_${authType}`;
  const obj = rowId === 'root' ? null : rowId.replace('dir-', '');
  const key = rowId === 'root' ? code : `f:${code}|${obj}|PDDIR`;
  if (key in changedMap) return changedMap[key];
  return !!checkedMap[key];
}

function isFolderChanged(rowId: string, authType: string): boolean {
  const code = folderTreeData.value[0]?.authCodes?.[authType] || `FolderAuthority_${authType}`;
  const obj = rowId === 'root' ? null : rowId.replace('dir-', '');
  const key = rowId === 'root' ? code : `f:${code}|${obj}|PDDIR`;
  return key in changedMap;
}

function toggleFolderPerm(rowId: string, authType: string, folderId?: number) {
  const code = folderTreeData.value[0]?.authCodes?.[authType] || `FolderAuthority_${authType}`;
  const obj = rowId === 'root' ? null : String(folderId || rowId.replace('dir-', ''));
  const key = rowId === 'root' ? code : `f:${code}|${obj}|PDDIR`;
  const original = !!checkedMap[key];
  const current = key in changedMap ? changedMap[key] : original;
  const next = !current;
  if (next === original) delete changedMap[key]; else changedMap[key] = next;
}

onMounted(async () => { await Promise.all([loadTree(), loadAllAuth()]).then(() => loadPddir()); });
</script>

<style scoped>
.perm-page { display: flex; height: calc(100vh - 86px); margin: -16px; background: #f5f7fa; overflow: hidden; }
.perm-left { width: 280px; flex-shrink: 0; background: #fff; border-right: 1px solid #e4e7ed; display: flex; flex-direction: column; }
.left-header { padding: 12px; border-bottom: 1px solid #e4e7ed; }
.left-header :deep(.el-radio-group) { width: 100%; display: flex; }
.left-header :deep(.el-radio-button) { flex: 1; }
.left-header :deep(.el-radio-button__inner) { width: 100%; text-align: center; }
.mt-2 { margin-top: 8px; }
.perm-left :deep(.el-tree) { flex: 1; overflow: auto; padding: 8px; }
.perm-left :deep(.el-tree-node__content) { height: 36px; line-height: 36px; }
.tree-node { display: flex; align-items: center; font-size: 14px; }
.ml-1 { margin-left: 4px; }

.perm-right { flex: 1; display: flex; flex-direction: column; overflow: hidden; margin: 8px; background: #fff; border-radius: 8px; border: 1px solid #e4e7ed; }
.right-toolbar { display: flex; justify-content: space-between; align-items: center; padding: 8px 16px; border-bottom: 1px solid #e4e7ed; flex-shrink: 0; }
.empty-hint { flex: 1; display: flex; align-items: center; justify-content: center; color: #909399; font-size: 16px; }

.perm-tabs { flex: 1; display: flex; flex-direction: column; overflow: hidden; }
.perm-tabs :deep(.el-tabs__header) { margin: 0 16px; flex-shrink: 0; }
.perm-tabs :deep(.el-tabs__content) { flex: 1; overflow: hidden; }
.perm-tabs :deep(.el-tab-pane) { height: 100%; }

.matrix-wrap { height: 100%; overflow: auto; }
.matrix-wrap :deep(.el-table) { height: 100%; }
.matrix-wrap :deep(.el-table__body-wrapper) { overflow-y: auto; }

.cell-wrap { display: flex; align-items: center; justify-content: center; gap: 2px; }
.time-icon { cursor: pointer; font-size: 14px; opacity: 0.6; }
.time-icon:hover { opacity: 1; }
.row-clickable { cursor: pointer; }
.row-clickable:hover { color: #409eff; }
.col-clickable { cursor: pointer; user-select: none; }
.col-clickable:hover { color: #409eff; }
.na-cell { color: #dcdfe6; }
.changed :deep(.el-checkbox__inner) { border-color: #e6a23c !important; background-color: #fdf6ec !important; }
.changed :deep(.el-checkbox__input.is-checked .el-checkbox__inner) { border-color: #e6a23c !important; background-color: #e6a23c !important; }

.flex{display:flex}.items-center{align-items:center}.gap-2{gap:8px}
.font-medium{font-weight:500}
</style>
