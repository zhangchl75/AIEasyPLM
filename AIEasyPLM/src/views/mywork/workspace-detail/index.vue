<template>
  <div class="workspace-detail-container">
    <!-- 工作区信息（可编辑） -->
    <el-card shadow="never" class="mb-4">
      <template #header>
        <div class="flex justify-between items-center">
          <span class="text-lg font-medium">工作区：{{ work.workName }}</span>
          <el-tag size="small">{{ work.objectClass==='PDMAT'?'零部件工作区':'文档工作区' }}</el-tag>
        </div>
      </template>
      <el-form :model="work" label-width="90px">
        <div class="edit-form-grid">
          <el-form-item label="工作位置" class="form-item-flex">
            <el-select
              v-model="work.workPosition"
              clearable
              @change="saveWork"
              placeholder="选择工作位置"
              @focus="openDirPicker('workPosition')"
            >
              <el-option
                v-for="(item, key) in dirOptions"
                :key="key"
                :label="dirFullPath(key)"
                :value="key"
              />
            </el-select>
          </el-form-item>
          <el-form-item label="文档分类" class="form-item-flex">
            <el-select v-model="work.documentClass" clearable @change="saveWork">
              <el-option v-for="d in ddclList" :key="d.fileClassCode" :label="d.fileClassName" :value="d.fileClassCode" />
            </el-select>
          </el-form-item>
          <el-form-item label="零部件分类" class="form-item-flex">
            <el-select v-model="work.partClass" clearable @change="saveWork">
              <el-option v-for="(name,code) in dicMap.partClass" :key="code" :label="name" :value="code" />
            </el-select>
          </el-form-item>
          <el-form-item label="存储位置" class="form-item-flex">
            <el-select
              v-model="work.storePosition"
              clearable
              @change="saveWork"
              placeholder="选择存储位置"
              @focus="openDirPicker('storePosition')"
            >
              <el-option
                v-for="(item, key) in dirOptions"
                :key="key"
                :label="dirFullPath(key)"
                :value="key"
              />
            </el-select>
          </el-form-item>
        </div>
      </el-form>
    </el-card>

    <!-- 目录选择弹窗 -->
    <el-dialog
      v-model="showDirPicker"
      :title="dirPickerTitle"
      :width="'80%'"
      :style="{ maxWidth: '600px' }"
      :append-to-body="true"
      @close="selectedDirNode=null"
    >
      <div v-if="selectedDirNode" class="dir-selected-hint">
        已选择：<span class="dir-selected-path">{{ dirFullPath(String(selectedDirNode.id)) }}</span>
      </div>
      <div class="dir-tree-container">
        <el-tree
          ref="dirTreeRef"
          :data="dirTree"
          :props="{ label: 'dirName', children: 'children' }"
          node-key="id"
          default-expand-all
        >
          <template #default="{ data }">
            <span
              :class="data._isDir ? 'dir-tree-item' : 'dir-tree-category'"
              @click.stop="onDirNodeClick(data)"
            >{{ data.dirName }}</span>
          </template>
        </el-tree>
      </div>
      <template #footer>
        <el-button @click="showDirPicker=false">取消</el-button>
        <el-button type="primary" @click="confirmDirPicker">确定</el-button>
      </template>
    </el-dialog>

    <!-- 文件列表 + 关联对象 左右布局（可拖拽调整宽度） -->
    <div class="content-row">
    <!-- 文件列表（树形） -->
    <el-card shadow="never" class="file-list-card" :style="{width:fileListWidth+'px'}">
      <template #header>
        <div class="flex justify-between items-center">
          <div class="flex items-center gap-2">
            <el-button :icon="fileCardCollapsed?'ArrowRight':'ArrowDown'" link size="small" @click="fileCardCollapsed=!fileCardCollapsed" />
            <span class="text-base font-medium">文件列表</span>
          </div>
          <div class="flex gap-2 file-header-actions">
            <input ref="folderInput" type="file" webkitdirectory @change="onFolderSelected" style="display:none" />
            <input ref="structureInputRef" type="file" accept=".txt" @change="onStructureFileSelected" style="display:none" />
            <el-upload :auto-upload="false" :show-file-list="false" multiple @change="onFilesSelected">
              <el-button type="primary" size="small" title="添加文件">+</el-button>
            </el-upload>
            <el-button size="small" title="选择文件夹" @click="folderInput.click()">📁</el-button>
            <el-button type="success" size="small" :disabled="!checkedFiles.length" title="创建文档" @click="handleCreateDoc">📄</el-button>
            <el-button type="warning" size="small" :disabled="!checkedFiles.length" title="创建零部件" @click="handleCreatePart">🔧</el-button>
            <el-dropdown trigger="click">
              <el-button size="small" title="更多">▾</el-button>
              <template #dropdown>
                <el-dropdown-menu>
                  <el-dropdown-item @click="handleSelectAll">全选</el-dropdown-item>
                  <el-dropdown-item @click="handleDeselectAll">全部取消</el-dropdown-item>
                  <el-dropdown-item divided :disabled="!checkedSet.size" @click="handleDeleteSelected">删除选中项</el-dropdown-item>
                  <el-dropdown-item @click="setFileFilter('all')">{{ fileFilter==='all'?'✓ ':'' }}显示全部</el-dropdown-item>
                  <el-dropdown-item @click="setFileFilter('uncreated')">{{ fileFilter==='uncreated'?'✓ ':'' }}显示未创建</el-dropdown-item>
                  <el-dropdown-item @click="setFileFilter('noPart')">{{ fileFilter==='noPart'?'✓ ':'' }}显示零部件未创建</el-dropdown-item>
                </el-dropdown-menu>
              </template>
            </el-dropdown>
          </div>
        </div>
      </template>
      <div v-show="!fileCardCollapsed">
      <el-tree
        v-if="treeVisible"
        ref="fileTreeRef"
        :key="treeKey"
        :data="fileTree"
        :props="{ label: 'name', children: 'children', isLeaf: 'isLeaf' }"
        node-key="subPath"
        lazy
        :load="loadTreeNode"
        highlight-current
        @current-change="onFileClick"
      >
        <template #default="{ data }">
          <div class="file-tree-node-mini">
            <!-- 第1行：checkbox + 图标 + 文件名（左）+ 文件大小（右） -->
            <div class="ftn-row1">
              <el-checkbox
                :model-value="isNodeChecked(data)"
                :indeterminate="data.type==='dir' && !isNodeChecked(data) && hasCheckedDescendant(data)"
                @change="(v:any)=>toggleNodeCheck(data,v)"
                @click.stop
                class="file-tree-check"
              />
              <span class="file-tree-icon">
                <img v-if="data.type==='dir'" src="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath fill='%23e6a23c' d='M10 4H4c-1.1 0-2 .9-2 2v12c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2V8c0-1.1-.9-2-2-2h-8l-2-2z'/%3E%3C/svg%3E" class="file-icon-img" />
                <img v-else :src="`/api/DDTP/icon/${getExt(data.name)}`" class="file-icon-img" @error="onIconError" :title="fileTypeName(data)" />
              </span>
              <span class="ftn-name" :title="data.name">{{ data.name }}</span>
              <span v-if="data.type!=='dir'" class="ftn-size">{{ formatSize(data.size) }}</span>
              <el-tag v-else type="info" size="small">文件夹</el-tag>
            </div>
            <!-- 第2行：状态标签 + 操作按钮（靠右） -->
            <div v-if="data.type!=='dir'" class="ftn-row2">
              <span class="ftn-status">
                <el-tag :type="(data.objects||[]).length?'success':'info'" size="small">{{ formatPlmStatus(data.objects) }}</el-tag>
              </span>
              <span class="ftn-actions">
                <el-button link type="primary" size="small" @click.stop="handleOpenFile(data)">打开</el-button>
                <el-button link type="warning" size="small" @click.stop="openRenameDialog(data)">重命名</el-button>
                <el-button link type="danger" size="small" @click.stop="handleDeleteFile(data)">删除</el-button>
              </span>
            </div>
          </div>
        </template>
      </el-tree>
      </div>
    </el-card>

    <!-- 重命名弹窗 -->
    <el-dialog v-model="showRenameDialog" title="重命名" width="420px">
      <el-form label-width="80px">
        <el-form-item label="原名称">
          <span class="text-sm text-gray-500">{{ renameTarget?.name }}</span>
        </el-form-item>
        <el-form-item label="新名称">
          <el-input v-model="renameNewName" @keyup.enter="handleRename" placeholder="输入新名称" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showRenameDialog=false">取消</el-button>
        <el-button type="primary" :disabled="!renameNewName" @click="handleRename">确定</el-button>
      </template>
    </el-dialog>

    <!-- 拖拽分隔条 -->
    <div class="splitter-bar" @mousedown="startSplitterDrag"></div>

    <!-- 关联对象 -->
    <el-card shadow="never" class="assoc-objects-card">
      <template #header>
        <div class="flex justify-between items-center">
          <span class="text-base font-medium">关联对象 － {{ checkedFiles.length>1?'多选':(selectedFile?.name||'请点击文件行查看') }}</span>
          <div class="flex gap-2">
            <el-button size="small" @click="handleCheckIn" :disabled="!canCheckIn">🔓 检入</el-button>
            <el-button size="small" @click="handleCheckOut" :disabled="!canCheckOut">🔒 检出</el-button>
            <el-button size="small" @click="handleUndoCheckOut" :disabled="!canUndoCheckOut">↩️ 撤销检出</el-button>
            <el-divider direction="vertical" />
            <el-button size="small" @click="refreshAssocObjects">🔄 刷新</el-button>
            <el-dropdown trigger="click">
              <el-button size="small">更多 ▾</el-button>
              <template #dropdown>
                <el-dropdown-menu>
                  <el-dropdown-item @click="objFilter='all'">{{ objFilter==='all'?'✓ ':'' }}显示全部</el-dropdown-item>
                  <el-dropdown-item @click="objFilter='doc'">{{ objFilter==='doc'?'✓ ':'' }}显示文档</el-dropdown-item>
                  <el-dropdown-item @click="objFilter='part'">{{ objFilter==='part'?'✓ ':'' }}显示零部件</el-dropdown-item>
                  <el-dropdown-item divided :disabled="!selectedObjRows.length" @click="handleChangeStorage">修改存储位置</el-dropdown-item>
                  <el-dropdown-item :disabled="!selectedObjRows.length" @click="handleMoveObjects">移动对象</el-dropdown-item>
                  <el-dropdown-item :disabled="!selectedObjRows.length" @click="handleCopyObjects">复制对象</el-dropdown-item>
                </el-dropdown-menu>
              </template>
            </el-dropdown>
          </div>
        </div>
      </template>
      <el-table :data="currentObjects" border table-layout="fixed" @selection-change="s=>selectedObjRows=s">
        <template #empty><span style="color:#909399">暂未创建 PLM 对象</span></template>
        <el-table-column type="selection" width="40" fixed="left" />
        <el-table-column label="类型" width="80">
          <template #default="{row}">
            <el-tag :type="row?.objectClass==='PDDFL'?'':'warning'">{{ row?.objectClass==='PDDFL'?'文档':'零部件' }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="objectName" label="对象名称" show-overflow-tooltip />
        <el-table-column prop="objectCode" label="对象编号" width="120" />
        <el-table-column label="对象分类" width="100" show-overflow-tooltip>
          <template #default="{row}">{{ row?.objectCategory||'-' }}</template>
        </el-table-column>
        <el-table-column prop="objectVersion" label="版本" width="70" />
        <el-table-column label="生命周期状态" width="110">
          <template #default="{row}"><el-tag>{{ stateMap[row?.objectState]||row?.objectState||'-' }}</el-tag></template>
        </el-table-column>
        <el-table-column label="工作状态" width="90">
          <template #default="{row}"><el-tag :type="row?.checkoutStatus==='检出'?'warning':'success'">{{ row?.checkoutStatus||'-' }}</el-tag></template>
        </el-table-column>
        <el-table-column label="存放位置" show-overflow-tooltip>
          <template #default="{row}">{{ dirFullPath(row.groupCodeName)||row.groupCodeName||'-' }}</template>
        </el-table-column>
        <el-table-column label="工作位置" show-overflow-tooltip>
          <template #default="{row}">{{ dirFullPath(row.workPositionCode)||row.workPositionCode||'-' }}</template>
        </el-table-column>
        <el-table-column label="操作" width="100" fixed="right">
          <template #default="{row}">
            <div class="op-cell">
              <el-button link type="primary" size="small" title="查看详细信息" @click="handleObjectDetail(row)">详细</el-button>
              <el-button link type="success" size="small" title="更新属性" @click="handleUpdateProperties(row)">属性</el-button>
              <el-button link type="warning" size="small" title="导入结构" @click="handleImportStructure(row)">结构</el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>  <!-- /.content-row -->
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "WorkSpaceDetail" });
import { ref, reactive, computed, onMounted, nextTick } from "vue";
import { ElMessage, ElMessageBox } from "element-plus";
import { useRoute, useRouter } from "vue-router";
import { storageLocal } from "@pureadmin/utils";
import { http } from "@/utils/http";
import { handleAliveRoute } from "@/router/utils";
import { useMultiTagsStoreHook } from "@/store/modules/multiTags";

const route = useRoute();
const router = useRouter();
// sessionStorage 兜底：keepAlive 失效时仍能恢复 workId 重新加载数据
const SESSION_KEY = "workspace-detail-workId";
const workId = Number(route.query.id) || Number(sessionStorage.getItem(SESSION_KEY)) || 0;
if (workId) sessionStorage.setItem(SESSION_KEY, String(workId));
const work = ref<any>({});
const fileTree = ref<any[]>([]);
const fileTreeRef = ref();
const treeKey = ref(0);
const treeVisible = ref(true);
const folderInput = ref();
const checkedSet = ref(new Set<string>());
const checkedFiles = computed(() => {
  const result: any[] = [];
  checkedSet.value.forEach(k => {
    const node = fileTreeRef.value?.getNode(k);
    if (node?.data && node.data.type !== 'dir') {
      result.push(node.data);
    }
  });
  return result;
});
const selectedFile = ref<any>(null);
const selectedObjRows = ref<any[]>([]);
const objectsVersion = ref(0);
const fileFilter = ref('all');
const objFilter = ref('all');
const fileCardCollapsed = ref(false);
const fileListWidth = ref(420); // 文件列表默认宽度 420px，可拖拽调整
// 结构文件 & PDCNT 映射（前端解析，后端仅执行 DB 更新）
const structureContent = ref('');
const structureInputRef = ref<HTMLInputElement>();
const pdcntAll = ref<any[]>([]);
const aclnColumns = ref<Record<string,string[]>>({}); // { PDDFL: ["col1","col2",...], PDMAT: [...], PDMVE: [...] }
const dirPickerMode = ref<'storePosition'|'workPosition'|'moveObjects'|'copyObjects'|'changeStorage'>('storePosition');
const dirPickerTitle = computed(() => {
  const map:Record<string,string> = {
    storePosition:'选择存储位置', workPosition:'选择工作位置',
    moveObjects:'移动对象 — 选择目标目录', copyObjects:'复制对象 — 选择目标目录',
    changeStorage:'修改存储位置 — 选择目标目录'
  };
  return map[dirPickerMode.value] || '选择目录';
});

// 目录选项，用于下拉框
const dirOptions = computed(() => {
  const options: Record<string, any> = {};
  dirTree.value.forEach((category: any) => {
    if (category.children) {
      category.children.forEach((dir: any) => {
        if (dir._isDir) {
          options[dir.id] = dir;
        }
      });
    }
  });
  return options;
});
function setFileFilter(v:string){fileFilter.value=v;refreshFileTree(true);}
function isFileVisible(data:any):boolean{
  if(fileFilter.value==='all'||data.type==='dir') return true;
  const objs=data.objects||[];
  if(fileFilter.value==='uncreated') return objs.length===0;
  if(fileFilter.value==='noPart') return !objs.some((o:any)=>o.objectClass==='PDMAT');
  return true;
}
function objFilterFn(list:any[]):any[]{
  if(objFilter.value==='doc') return list.filter((o:any)=>o.objectClass==='PDDFL');
  if(objFilter.value==='part') return list.filter((o:any)=>o.objectClass==='PDMAT');
  return list;
}
// 聚合：当前选中文件 + 所有勾选文件的关联对象（去重）
const currentObjects = computed(() => {
  void objectsVersion.value; // 依赖，refreshPlmObjectsOnTree 后触发重算
  const list:any[]=[];
  const seen=new Set<string>();
  const add=(objs:any[])=>{
    objs.forEach(o=>{
      const k=`${o.objectClass}_${o.objectId}`;
      if(!seen.has(k)){seen.add(k);list.push(o);}
    });
  };
  // 当前选中文件的对象
  if(selectedFile.value?.objects) add(selectedFile.value.objects);
  // 勾选文件的对象
  checkedFiles.value.forEach((f:any)=>add(f.objects||[]));
  list.sort((a,b)=>(a.objectName||'').localeCompare(b.objectName||''));
  return objFilterFn(list);
});
// PLM 对象映射（全局加载一次，树节点懒加载时复用）
const docMap:Record<string,any>={};
const docById:Record<number,any>={};
const partById:Record<number,any>={};
const ptdByDoc:Record<number,any[]>={};
const dirObjMap:Record<string,number>={}; // "ObjectClass_ObjectId" → PDDIRId
const userNameMap = ref<Record<string,string>>({});
const ddclNameMap = ref<Record<string,string>>({});
const ddclList = ref<any[]>([]);
const stateMap = ref<Record<string,string>>({});
const dicMap = reactive<{partClass:Record<string,string>}>({partClass:{}});
const currentAccount = storageLocal().getItem<any>("user-info")?.username??"";
// 目录树
const showDirPicker = ref(false);
const dirTreeRef = ref();
const dirTree = ref<any[]>([]);
const selectedDirNode = ref<any>(null);
const dirMap = new Map<string, any>();  // dirCode → PDDIR item
const idMap = new Map<number, any>();  // id → PDDIR item
const folderTypeMap = ref<Record<string,string>>({});
const ddtpMap = ref<Record<string,string>>({});
const initializing = ref(true);

// ====== 拖拽分隔条 ======
function startSplitterDrag(e:MouseEvent){
  e.preventDefault();
  const startX=e.clientX;
  const startWidth=fileListWidth.value;
  const onMove=(ev:MouseEvent)=>{
    const delta=ev.clientX-startX;
    const w=Math.max(220,Math.min(800,startWidth+delta));
    fileListWidth.value=w;
  };
  const onUp=()=>{
    document.removeEventListener('mousemove',onMove);
    document.removeEventListener('mouseup',onUp);
  };
  document.addEventListener('mousemove',onMove);
  document.addEventListener('mouseup',onUp);
}

async function loadWork(){
  initializing.value = true;
  const [wR,ddclR,partR,usrR,stR,pddirR,ftR,docR,partMatR,ptdR,ddtpR,dirobjR,
    pdcntR,aclnDdflR,aclnDmatR,aclnDmveR]=await Promise.all([
    http.get<any>(`/api/PDMWORK/${workId}`),
    http.get<any>("/api/DDCL?pageSize=999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=零部件分类"),
    http.get<any>("/api/AUSR?pageSize=9999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=生命周期状态"),
    http.get<any>("/api/PDDIR?pageSize=9999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=文件夹类型"),
    http.get<any>("/api/PDDFL?pageSize=9999"),
    http.get<any>("/api/PDMAT?pageSize=9999"),
    http.get<any>("/api/PDPTD?pageSize=9999"),
    http.get<any>("/api/DDTP?pageSize=9999"),
    http.get<any>("/api/PDDIROBJ?pageSize=99999"),
    // PDCNT 属性映射 + ACLN 列名验证 → 前端计算字段更新，后端仅执行 DB UPDATE
    http.get<any>("/api/PDCNT?pageSize=9999"),
    http.get<any>("/api/ACLN?tableName=PDDFL&pageSize=9999"),
    http.get<any>("/api/ACLN?tableName=PDMAT&pageSize=9999"),
    http.get<any>("/api/ACLN?tableName=PDMVE&pageSize=9999")
  ]);
  if(ddclR.code===200){ddclList.value=ddclR.data.items||[];const m:Record<string,string>={};ddclList.value.forEach((d:any)=>m[d.fileClassCode]=d.fileClassName);ddclNameMap.value=m;}
  if(partR.code===200){const m:Record<string,string>={};partR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.partClass=m;}
  if(stR.code===200){const m:Record<string,string>={};stR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);stateMap.value=m;}
  if(usrR.code===200){const m:Record<string,string>={};usrR.data.items.forEach((u:any)=>m[u.account]=u.accountName||u.account);userNameMap.value=m;}
  if(ftR.code===200){const m:Record<string,string>={};ftR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);folderTypeMap.value=m;}
  // 构建 PLM 对象映射（一次加载，所有树节点复用）
  if(docR.code===200){(docR.data.items||[]).forEach((d:any)=>{docMap[d.fileName]=d;docById[d.id]=d;});}
  if(partMatR.code===200){(partMatR.data.items||[]).forEach((p:any)=>{partById[p.id]=p;});}
  if(ptdR.code===200){(ptdR.data.items||[]).forEach((t:any)=>{if(t.pddflId){if(!ptdByDoc[t.pddflId])ptdByDoc[t.pddflId]=[];ptdByDoc[t.pddflId].push(t);}});}
  // 构建 DDTP 扩展名→类型中文名映射
  if(ddtpR.code===200){const m:Record<string,string>={};(ddtpR.data.items||[]).forEach((d:any)=>{const sfx=(d.suffix||'').replace(/^\./,'').toLowerCase();if(sfx)m[sfx]=d.fileTypeCodeName||sfx.toUpperCase();});ddtpMap.value=m;}
  // 构建 PDDIROBJ → PDDIRId 映射（ObjectClass_ObjectId → PDDIRId，用于"工作位置"列）
  if(dirobjR.code===200){Object.keys(dirObjMap).forEach(k=>delete dirObjMap[k]);(dirobjR.data.items||[]).forEach((r:any)=>{
    const key=`${r.objectClass}_${r.objectId}`;
    if(!dirObjMap[key]) dirObjMap[key]=r.pddirId; // 每个对象取第一个 PDDIRId
  });}
  // 构建 PDDIR 目录树和查找映射
  if(pddirR.code===200){
    const items=pddirR.data.items||[];
    dirMap.clear();idMap.clear();
    items.forEach((d:any)=>{dirMap.set(d.dirCode,d);idMap.set(d.id,d);});
    dirTree.value=buildDirTree(items);
  }
  if(wR.code===200){
    work.value=wR.data||{};
  }
  // PDCNT 属性映射列表
  if(pdcntR.code===200){pdcntAll.value=(pdcntR.data.items||[]).filter((p:any)=>p.isUsed);}
  // ACLN 列名：用于前端验证哪些字段可更新
  if(aclnDdflR.code===200){aclnColumns.value['PDDFL']=(aclnDdflR.data.items||[]).map((a:any)=>a.columnname).filter(Boolean);}
  if(aclnDmatR.code===200){aclnColumns.value['PDMAT']=(aclnDmatR.data.items||[]).map((a:any)=>a.columnname).filter(Boolean);}
  if(aclnDmveR.code===200){aclnColumns.value['PDMVE']=(aclnDmveR.data.items||[]).map((a:any)=>a.columnname).filter(Boolean);}
  initializing.value = false;
}

function buildDirTree(items:any[]):any[]{
  const map=new Map<number,any>();
  items.forEach(i=>{i.children=[];map.set(i.id,i);i._isDir=true;});  // 标记真实目录
  // 建立父子关系
  items.forEach(i=>{
    if(i.pId&&map.has(i.pId)) map.get(i.pId).children.push(i);
  });
  // 找出根节点（pId为空或父节点不在列表中）
  const roots=items.filter(i=>!i.pId||!map.has(i.pId));
  // 按 folderType 分组
  const groups=new Map<string,any[]>();
  roots.forEach(i=>{
    const ft=i.folderType||'';
    if(!groups.has(ft)) groups.set(ft,[]);
    groups.get(ft)!.push(i);
  });
  // 构建分类节点
  const result:any[]=[];
  groups.forEach((children,ft)=>{
    result.push({
      id:-Math.abs(hashCode(ft)),  // 合成 ID，避免与真实 ID 冲突
      dirCode:'',
      dirName:folderTypeMap.value[ft]||ft||'未分类',
      children,
      _isDir:false  // 分类节点不可选
    });
  });
  return result;
}
function hashCode(s:string):number{
  let h=0;for(let i=0;i<s.length;i++){h=((h<<5)-h)+s.charCodeAt(i);h|=0;}return h;
}

function dirFullPath(key?:string):string{
  if(!key) return '';
  // 支持 dirCode 和 id 两种查找方式
  let item=dirMap.get(key);
  if(!item){const n=Number(key);if(!isNaN(n)) item=idMap.get(n);}
  if(!item){
    // 兜底：在 selectedDirNode 中可能有完整数据
    if(selectedDirNode.value&&(selectedDirNode.value.dirCode===key||String(selectedDirNode.value.id)===key)){
      item=selectedDirNode.value;
    }
  }
  if(!item) return key;
  const parts:string[]=[];
  let cur=item;
  while(cur){parts.unshift(cur.dirName);cur=cur.pId&&idMap.has(cur.pId)?idMap.get(cur.pId):null;}
  return parts.join('/');
}

function openDirPicker(mode: 'storePosition'|'workPosition'|'moveObjects'|'copyObjects'|'changeStorage'){
  dirPickerMode.value = mode;
  selectedDirNode.value=null;
  showDirPicker.value=true;
}
function clearDirField(field:string){
  (work.value as any)[field]='';
  saveWork();
}

function onDirNodeClick(data:any){
  if(!data) return;
  // 仅真实目录节点可选（_isDir 标记由 buildDirTree 添加）
  if(!data._isDir){
    ElMessage.info('请选择子目录，不能选择分类标题');
    return;
  }
  selectedDirNode.value = data;
  ElMessage.success('已选择：' + data.dirName);

  // 如果是从下拉框触发的，关闭弹窗并更新值
  if (dirPickerMode.value === 'workPosition') {
    work.value.workPosition = String(data.id);
    showDirPicker.value = false;
    saveWork();
  } else if (dirPickerMode.value === 'storePosition') {
    work.value.storePosition = String(data.id);
    showDirPicker.value = false;
    saveWork();
  }
}

async function confirmDirPicker(){
  if(!selectedDirNode.value){ElMessage.warning('请先选择一个目录');return;}

  // 只处理移动对象、复制对象、修改存储位置的逻辑
  const mode = dirPickerMode.value;
  if(mode==='moveObjects'||mode==='copyObjects'||mode==='changeStorage'){
    if(!selectedObjRows.value.length){ElMessage.warning('请先在关联对象表中勾选对象');return;}
    const label = mode==='moveObjects'?'移动':(mode==='copyObjects'?'复制':'修改存储位置');
    try{
      await ElMessageBox.confirm(`确定${label} ${selectedObjRows.value.length} 个对象到 "${selectedDirNode.value.dirName}"？`,'确认',{type:'warning'});
    }catch{return;}
    const pddirId = selectedDirNode.value.id as number;
    const dto = buildObjOpDto(pddirId);
    const url = `/api/PDMWORK/${workId}/${mode==='moveObjects'?'move-objects':(mode==='copyObjects'?'copy-objects':'change-storage')}`;
    const r = await http.request<any>('post', url, {data: dto});
    if(r.code===200){
      const cnt = r.data?.moved||r.data?.copied||r.data?.changed||0;
      ElMessage.success(`${label}成功：${cnt} 个`);
      await loadPlmMaps();
      refreshPlmObjectsOnTree();
    }else{ElMessage.error(r.message||`${label}失败`);}
  }

  showDirPicker.value=false;
}

async function saveWork(){
  if(initializing.value) return;
  await http.request<any>("put",`/api/PDMWORK/${workId}`,{data:{...work.value}});
}

// 树形懒加载（过滤 ~$ 临时文件，父节点勾选时自动勾选子节点）
async function loadTreeNode(node:any, resolve:Function){
  const subPath=node?.data?.subPath||'';
  const r=await http.get<any>(`/api/PDMWORK/${workId}/files`,{params:{subPath:subPath||undefined}});
  if(r.code===200){
    const items=(r.data.items||[])
      .filter((f:any)=>!f.name.startsWith('~$'))
      .filter((f:any)=>{
        if(fileFilter.value==='all'||f.type==='dir') return true;
        const objs=mapPlmObjects(f.name);
        if(fileFilter.value==='uncreated') return objs.length===0;
        if(fileFilter.value==='noPart') return !objs.some((o:any)=>o.objectClass==='PDMAT');
        return true;
      })
      .map((f:any)=>({
        ...f,
        isLeaf:f.type!=='dir',
        subPath:subPath?`${subPath}/${f.name}`:f.name,
        objects:mapPlmObjects(f.name)
      }));
    // 父节点已勾选 → 子节点自动勾选
    const parentSubPath=node?.data?.subPath;
    if(parentSubPath&&checkedSet.value.has(parentSubPath)){
      const next=new Set(checkedSet.value);
      items.forEach((i:any)=>next.add(i.subPath));
      checkedSet.value=next;
    }
    resolve(items);
    // 树刷新后自动展开第一级节点
    if (!node?.data?.subPath && !node.parent) {
      await nextTick();
      node.expand?.();
    }
  }else{resolve([]);}
}

function dirObjWorkPos(objectClass:string, objectId:number):string{
  const key = `${objectClass}_${objectId}`;
  return dirObjMap[key] ? String(dirObjMap[key]) : '';
}

function mapPlmObjects(fileName:string):any[]{
  const objects:any[]=[];
  const doc=docMap[fileName];
  if(doc){
    objects.push({
      objectClass:'PDDFL',objectId:doc.id,objectName:doc.fileName,objectCode:doc.fileNo,
      objectCategory:ddclNameMap.value[doc.fileClassCode]||doc.fileClassCode,
      objectVersion:doc.lastVersion||'A1.0',objectState:doc.state||'-',
      checkoutStatus:doc.checkoutStatus==false?'检入':'检出',
      groupCodeName:doc.dirCode,
      workPositionCode:dirObjWorkPos('PDDFL', doc.id)
    });
    // 去重：同一零件 ID 只取最新版本
    const seenParts=new Set<number>();
    const links=ptdByDoc[doc.id]||[];
    links.forEach(t=>{
      if(!t.pdmatId||seenParts.has(t.pdmatId)) return;
      seenParts.add(t.pdmatId);
      const p=partById[t.pdmatId];
      if(p) objects.push({
        objectClass:'PDMAT',objectId:p.id,objectName:p.iName,objectCode:p.iCode,
        objectCategory:dicMap.partClass[p.iType]||p.iType,
        objectVersion:p.lastVersion||'A1.0',objectState:p.state||'-',
        checkoutStatus:p.checkoutStatus==false?'检入':'检出',
        groupCodeName:p.dirCode,
        workPositionCode:dirObjWorkPos('PDMAT', p.id)
      });
    });
  }
  return objects;
}

function formatSize(bytes:number):string{
  if(!bytes||bytes===0)return '';
  if(bytes<1024)return bytes+' B';
  if(bytes<1048576)return (bytes/1024).toFixed(1)+' KB';
  return (bytes/1048576).toFixed(1)+' MB';
}

function getExt(name:string):string{return (name||'').split('.').pop()?.toLowerCase()||'';}
function formatPlmStatus(objs:any[]):string{
  if(!objs||!objs.length) return '未创建';
  const docs=objs.filter((o:any)=>o.objectClass==='PDDFL').length;
  const parts=objs.filter((o:any)=>o.objectClass==='PDMAT').length;
  const parts_arr:string[]=[];
  if(docs) parts_arr.push(`文档${docs}`);
  if(parts) parts_arr.push(`零部件${parts}`);
  return '已创建：'+parts_arr.join(' ');
}

function fileTypeName(data:any):string{
  if(data.type==='dir') return '文件夹';
  const ext=getExt(data.name);
  return ddtpMap.value[ext]||ext.toUpperCase();
}

function onIconError(e:Event){
  (e.target as HTMLImageElement).style.display='none';
}
function isNodeChecked(data:any):boolean{return checkedSet.value.has(data.subPath);}
function hasCheckedDescendant(data:any):boolean{
  if(data.type!=='dir') return false;
  const tn=fileTreeRef.value?.getNode(data.subPath);
  if(!tn||!tn.childNodes||!tn.childNodes.length) return false;
  const check=(n:any):boolean=>{
    if(checkedSet.value.has(n.data?.subPath)) return true;
    if(n.childNodes&&n.childNodes.length) return n.childNodes.some(check);
    return false;
  };
  return tn.childNodes.some(check);
}
function toggleNodeCheck(data:any,val:any){
  const next=new Set(checkedSet.value);
  const treeNode=fileTreeRef.value?.getNode(data.subPath);
  const toggleRecursive=(tn:any)=>{
    if(!tn) return;
    if(val) next.add(tn.data?.subPath); else next.delete(tn.data?.subPath);
    if(tn.childNodes&&tn.childNodes.length) tn.childNodes.forEach(toggleRecursive);
  };
  toggleRecursive(treeNode);
  checkedSet.value=next;
}

// 遍历已加载树节点收集 subPath
function collectLoadedKeys():string[]{
  const keys:string[]=[];
  const rootNodes=fileTreeRef.value?.store?.root?.childNodes||[];
  const walk=(nodes:any[])=>{
    nodes.forEach((n:any)=>{
      keys.push(n.data?.subPath);
      if(n.childNodes&&n.childNodes.length) walk(n.childNodes);
    });
  };
  walk(rootNodes);
  return keys.filter(Boolean);
}

function handleSelectAll(){
  checkedSet.value=new Set(collectLoadedKeys());
}
function handleDeselectAll(){
  checkedSet.value=new Set();
}

async function handleDeleteSelected(){
  if(!checkedSet.value.size) return;
  const items:string[]=Array.from(checkedSet.value);
  try{
    await ElMessageBox.confirm(`确定删除 ${items.length} 个选中项？此操作不可恢复。`,'批量删除',{type:'warning'});
  }catch{return;}
  let ok=0;
  for(const p of items){
    const node=fileTreeRef.value?.getNode(p);
    const data=node?.data; if(!data) continue;
    const ep=encodeURIComponent(p);
    const r=await http.get<any>(`/api/PDMWORK/${workId}/files/delete?path=${ep}&isDir=${data.type==='dir'}`);
    if(r.code===200) ok++;
  }
  ElMessage.success(`删除了 ${ok} 个`);
  refreshFileTree();
}

async function refreshAssocObjects(){
  await loadPlmMaps();
  refreshPlmObjectsOnTree();
}
function refreshPlmObjectsOnTree(){
  if(!fileTreeRef.value?.store?.root?.childNodes) return;
  const walk=(nodes:any[])=>{
    nodes.forEach((n:any)=>{
      if(n.data&&n.data.type==='file') n.data.objects=mapPlmObjects(n.data.name);
      if(n.childNodes&&n.childNodes.length) walk(n.childNodes);
    });
  };
  walk(fileTreeRef.value.store.root.childNodes);
  objectsVersion.value++;
}
function handleObjectDetail(row:any){
  router.push({
    path:"/product/object-detail",
    query:{
      objectId:row.objectId,objectClass:row.objectClass,objectVersion:row.objectVersion,
      objectName:row.objectName||row.objectCode||'',objectCode:row.objectCode||''
    }
  });
}

// ====== 结构文件解析（前端） ======

/// 解析 Structure.txt 内容 → { fileName: attributesDict }
// ====== 结构树节点 ======
interface StructureNode {
  key: string;
  fileName: string;
  fullPath: string;
  count: number;
  attrs: Record<string,string>;
  children: StructureNode[];
}

/// 将 Structure.txt 解析为树结构（按 hierarchy key 的层级关系）
function buildStructureTree(content:string):StructureNode[]{
  const nodeMap=new Map<string,StructureNode>();
  const lines=content.split(/\r?\n/);
  for(const line of lines){
    if(!line.trim()||!line.includes('&')) continue;
    const parts=line.split('&');
    if(parts.length<4) continue;
    // 格式: count,key&fileName&fullPath&attr1:val1|attr2:val2|...
    const firstPart=parts[0].split(',');
    const key=firstPart.length>=2?firstPart.slice(1).join(','):firstPart[0];
    const fileName=parts[1].trim();
    const fullPath=parts[2].trim();
    const attrs:Record<string,string>={};
    const attrPairs=parts[3].split('|');
    for(const pair of attrPairs){
      const idx=pair.indexOf(':');
      if(idx>0){
        const k=pair.substring(0,idx).trim();
        const v=pair.substring(idx+1).trim();
        if(k&&v) attrs[k]=v;
      }
    }
    if(nodeMap.has(key)){
      // 累加出现次数（与旧 WinForm 代码一致：dicStructure[key][1]++）
      nodeMap.get(key)!.count++;
    }else{
      nodeMap.set(key,{key,fileName,fullPath,count:1,attrs,children:[]});
    }
  }
  // 按 key 的层级关系构建父子关系
  const roots:StructureNode[]=[];
  for(const [key,node] of nodeMap){
    const lastDot=key.lastIndexOf('.');
    if(lastDot>0){
      const parentKey=key.substring(0,lastDot);
      const parent=nodeMap.get(parentKey);
      if(parent) parent.children.push(node);
      else roots.push(node); // 父节点不存在，作为根
    }else{
      roots.push(node);
    }
  }
  return roots;
}

/// 在结构树中按 fileName 查找节点
function findStructureNode(nodes:StructureNode[],fileName:string):StructureNode|null{
  for(const n of nodes){
    if(n.fileName.toLowerCase()===fileName.toLowerCase()) return n;
    const found=findStructureNode(n.children,fileName);
    if(found) return found;
  }
  return null;
}

/// 递归构建 BOM 导入节点（前端计算，找到 PLM 对象后构建 DTO）
/// @param parentCount 父节点在 Structure.txt 中的出现次数，用于计算子节点相对数量
function buildBomImportNodes(
  structChildren:StructureNode[],
  objectClass:string, // 'PDDFL' or 'PDMAT'
  parentCount:number = 1
):any[]{
  const result:any[]=[];
  for(const sn of structChildren){
    let childObj:any=null;
    if(objectClass==='PDDFL'){
      // 文档结构：子节点直接匹配文档
      childObj=docMap[sn.fileName];
      if(!childObj){
        // 尝试大小写不敏感
        const k=Object.keys(docMap).find(dk=>dk.toLowerCase()===sn.fileName.toLowerCase());
        if(k) childObj=docMap[k];
      }
    }else if(objectClass==='PDMAT'){
      // 零部件结构：先找文档 → 通过 PDPTD 找零部件
      const doc=docMap[sn.fileName]||Object.values(docMap).find((d:any)=>d.fileName?.toLowerCase()===sn.fileName.toLowerCase());
      if(doc){
        const ptds=ptdByDoc[doc.id]||[];
        if(ptds.length>0){
          childObj=partById[ptds[0].pdmatId];
        }
      }
    }
    if(!childObj){console.log(`[导入结构] 未找到PLM对象: ${sn.fileName}`);continue;}

    // 数量 = 子节点出现次数 / 父节点出现次数（与旧 WinForm 代码一致）
    const quantity = parentCount > 0 ? sn.count / parentCount : sn.count;

    const node:any={
      objectClass,
      objectId: String(childObj.id),
      objectVersion: childObj.lastVersion||'A1.0',
      objectName: childObj.fileName||childObj.iName||'',
      quantity,
      relativePath: sn.fullPath||'',
      children: buildBomImportNodes(sn.children, objectClass, sn.count)
    };
    result.push(node);
  }
  return result;
}

function parseStructureContent(content:string):Record<string,Record<string,string>>{
  const result:Record<string,Record<string,string>>={};
  const lines=content.split(/\r?\n/);
  for(const line of lines){
    if(!line.trim()||!line.includes('&')) continue;
    const parts=line.split('&');
    if(parts.length<4) continue;
    // 格式: count,key&fileName&fullPath&attr1:val1|attr2:val2|...
    const fileName=parts[1].trim();
    if(!fileName||result[fileName]) continue;
    // 解析属性: attr1:val1|attr2:val2|...
    const attrs:Record<string,string>={};
    const attrPairs=parts[3].split('|');
    for(const pair of attrPairs){
      const idx=pair.indexOf(':');
      if(idx>0){
        const k=pair.substring(0,idx).trim();
        const v=pair.substring(idx+1).trim();
        if(k&&v) attrs[k]=v;
      }
    }
    if(Object.keys(attrs).length>0) result[fileName]=attrs;
  }
  return result;
}

/// 根据文件名 + PDCNT 映射 + ACLN 列名 → 计算字段更新列表
function computeFieldUpdates(fileName:string, objectClass:string):{column:string,value:string}[]{
  const parsed=parseStructureContent(structureContent.value);
  const fileAttrs=parsed[fileName];
  if(!fileAttrs) return [];

  const ext=fileName.split('.').pop()?.toUpperCase()||'';
  // 筛选 PDCNT 映射：匹配文件扩展名 && IsUsed
  const mappings=pdcntAll.value.filter((p:any)=>p.fileType?.toUpperCase()===ext);

  const updates:{column:string,value:string}[]=[];
  const pdflCols=aclnColumns.value['PDDFL']||[];
  const pmatCols=aclnColumns.value['PDMAT']||[];
  const pmveCols=aclnColumns.value['PDMVE']||[];

  for(const m of mappings){
    if(!m.fileAttr||!fileAttrs[m.fileAttr]) continue;
    const val=fileAttrs[m.fileAttr];
    if(!val) continue;

    if(row.objectClass==='PDDFL'){
      // DocAttr → PDDFL 表字段
      if(m.docAttr&&pdflCols.some((c:string)=>c.toLowerCase()===m.docAttr.toLowerCase())){
        updates.push({column:m.docAttr,value:val});
      }
    }else if(row.objectClass==='PDMAT'){
      // PartAttr → PDMAT 表字段
      if(m.partAttr&&pmatCols.some((c:string)=>c.toLowerCase()===m.partAttr.toLowerCase())){
        updates.push({column:m.partAttr,value:val});
      }
      // PartVerAttr → PDMVE 表字段（用 PV_ 前缀标识版本表）
      if(m.partVerAttr&&pmveCols.some((c:string)=>c.toLowerCase()===m.partVerAttr.toLowerCase())){
        updates.push({column:'PV_'+m.partVerAttr,value:val});
      }
    }
  }
  return updates;
}

// ====== 更新属性（懒加载结构文件 + 前端计算字段更新 → 后端执行 DB UPDATE） ======

async function ensureStructureLoaded():Promise<boolean>{
  if(structureContent.value) return true;
  // 1. 尝试从后端读取（WorkDir 为共享目录时有效）
  const r=await http.get<any>(`/api/PDMWORK/${workId}/structure`);
  if(r.code===200&&r.data?.exists){
    structureContent.value=r.data.content;
    console.log(`[更新属性] 从后端加载结构文件，解析到 ${Object.keys(parseStructureContent(structureContent.value)).length} 个文件`);
    return true;
  }
  // 2. 后端不可达 → 弹窗选择本地文件
  const expectedPath=work.value.workDir
    ? `${work.value.workDir.replace(/\\/g,'/')}/${workId}/DocumentStructure/Structure.txt`
    : `{WorkDir}\\${workId}\\DocumentStructure\\Structure.txt`;
  try{
    await ElMessageBox.confirm(
      `请选择结构文件 Structure.txt\n\n预期位置：${expectedPath}`,
      '加载结构文件',
      {type:'info',confirmButtonText:'选择文件',cancelButtonText:'取消'}
    );
  }catch{return false;}
  return new Promise(resolve=>{
    const input=document.createElement('input');
    input.type='file';input.accept='.txt';
    input.onchange=async (e:Event)=>{
      const file=(e.target as HTMLInputElement).files?.[0];
      if(!file){resolve(false);return;}
      try{
        const buf=await file.arrayBuffer();
        let text=new TextDecoder('utf-8').decode(buf);
        // 检测是否为有效 UTF-8（如果包含乱码替换字符则回退到 GBK）
        if(text.includes('�')){
          text=new TextDecoder('gbk').decode(buf);
        }
        if(!text.trim()){ElMessage.warning('文件内容为空');resolve(false);return;}
        const parsed=parseStructureContent(text);
        if(Object.keys(parsed).length===0){ElMessage.warning('未能解析到有效的结构数据，请检查文件格式');resolve(false);return;}
        structureContent.value=text;
        ElMessage.success(`已加载结构文件，解析到 ${Object.keys(parsed).length} 个文件`);
        resolve(true);
      }catch(e:any){ElMessage.error('读取失败：'+(e?.message||''));resolve(false);}
    };
    input.click();
  });
}

// 自动更新属性（无确认弹窗，用于创建对象时自动调用）
async function autoUpdateFromStructure(fileName:string, objectClass:string, objectId:number){
  console.log(`[自动更新属性] 开始: fileName="${fileName}", objectClass="${objectClass}", objectId=${objectId}`);
  // 实时查询 ASYS 开关（而非预加载缓存）
  try{
    const asysR=await http.get<any>('/api/ASYS/value',{params:{key:'AllowImportFileAttr'}});
    console.log(`[自动更新属性] ASYS响应: code=${asysR.code}, fvalue="${asysR.data?.fvalue}"`);
    if(!(asysR.code===200&&asysR.data?.fvalue==='1')){
      console.log(`[自动更新属性] ASYS开关未开启，跳过`);
      return;
    }
  }catch(e:any){console.log(`[自动更新属性] ASYS查询异常:`, e);return;}
  // 1. 懒加载结构文件
  if(!await ensureStructureLoaded()){console.log(`[自动更新属性] 结构文件加载失败`);return;}
  // 2. 解析结构文件
  const parsed=parseStructureContent(structureContent.value);
  const parsedKeys=Object.keys(parsed);
  console.log(`[自动更新属性] 结构文件有${parsedKeys.length}个文件, 查找"${fileName}"`, parsedKeys.slice(0,5));
  const fileAttrs=parsed[fileName];
  if(!fileAttrs){console.log(`[自动更新属性] 结构文件中未找到: ${fileName}`);return;}
  console.log(`[自动更新属性] 文件属性:`, fileAttrs);
  // 3. PDCNT 映射
  const ext=fileName.split('.').pop()?.toUpperCase()||'';
  const mappings=pdcntAll.value.filter((p:any)=>p.fileType?.toUpperCase()===ext);
  console.log(`[自动更新属性] 扩展名="${ext}", PDCNT总数=${pdcntAll.value.length}, 匹配${mappings.length}条`);
  if(mappings.length===0){console.log(`[自动更新属性] PDCNT未配置类型: ${ext}`);return;}
  // 4. ACLN 列名
  const pdflCols=aclnColumns.value['PDDFL']||[];
  const pmatCols=aclnColumns.value['PDMAT']||[];
  const pmveCols=aclnColumns.value['PDMVE']||[];
  // 5. 计算字段更新
  const updates:{column:string,value:string}[]=[];
  for(const m of mappings){
    if(!m.fileAttr||!fileAttrs[m.fileAttr]) continue;
    const val=fileAttrs[m.fileAttr];
    if(!val) continue;
    if(objectClass==='PDDFL'){
      if(m.docAttr&&pdflCols.some((c:string)=>c.toLowerCase()===m.docAttr.toLowerCase())){
        updates.push({column:m.docAttr,value:val});
      }
    }else if(objectClass==='PDMAT'){
      if(m.partAttr&&pmatCols.some((c:string)=>c.toLowerCase()===m.partAttr.toLowerCase())){
        updates.push({column:m.partAttr,value:val});
      }
      if(m.partVerAttr&&pmveCols.some((c:string)=>c.toLowerCase()===m.partVerAttr.toLowerCase())){
        updates.push({column:'PV_'+m.partVerAttr,value:val});
      }
    }
  }
  console.log(`[自动更新属性] 计算出${updates.length}个字段更新`, updates);
  if(updates.length===0){console.log(`[自动更新属性] 无可用映射: ${fileName}`);return;}
  // 6. 提交更新（无确认弹窗）
  const r=await http.request<any>('post',`/api/PDMWORK/${workId}/update-properties`,{
    data:{objectClass,objectId,updates}
  });
  console.log(`[自动更新属性] 后端响应: code=${r.code}, updated=${r.data?.updated}, message=${r.message}`);
  if(r.code===200){
    console.log(`[自动更新属性] ✅ ${fileName} 更新${r.data?.updated||0}个字段`);
  }else{
    console.log(`[自动更新属性] ❌ ${fileName} 更新失败: ${r.message}`);
  }
}

async function handleUpdateProperties(row:any){
  // 1. 查找关联的文件名
  let fileName='';
  if(row.objectClass==='PDDFL'){
    fileName=row.objectName||'';
  }else if(row.objectClass==='PDMAT'){
    // 通过 PDPTD 表查找关联的文档：PDMATId + PDMATVersion → PDDFLId → PDDFL.FileName
    const ptd=Object.values(ptdByDoc).flat().find((t:any)=>
      t.pdmatId===row.objectId && t.pdmatVersion===row.objectVersion
    );
    const doc=docById[ptd?.pddflId];
    fileName=doc?.fileName||'';
  }
  if(!fileName){ElMessage.error('未找到关联的文件');return;}

  // 2. 懒加载结构文件（首次从服务端读取，不存在则弹窗选择本地文件）
  if(!await ensureStructureLoaded()) return;

  // 3. 解析结构文件
  const parsed=parseStructureContent(structureContent.value);
  const parsedKeys=Object.keys(parsed);
  console.log(`[更新属性] 结构文件解析到 ${parsedKeys.length} 个文件，查找: "${fileName}"`, parsedKeys.slice(0,10));

  const fileAttrs=parsed[fileName];
  if(!fileAttrs){
    // 尝试模糊匹配（忽略路径前缀）
    const matchKey=parsedKeys.find(k=>k.toLowerCase()===fileName.toLowerCase());
    if(matchKey){console.log(`[更新属性] 大小写不敏感匹配到: "${matchKey}"`);}
    ElMessage.warning(`结构文件中未找到文件 "${fileName}"\n已解析的文件（前10个）:\n${parsedKeys.slice(0,10).join('\n')}${parsedKeys.length>10?`\n...共${parsedKeys.length}个`:''}`);
    return;
  }
  console.log(`[更新属性] 文件属性:`, fileAttrs);

  // 4. 诊断：PDCNT 数据
  const ext=fileName.split('.').pop()?.toUpperCase()||'';
  console.log(`[更新属性] 文件扩展名: "${ext}", PDCNT总数: ${pdcntAll.value.length}`);
  const pdcntTypes=[...new Set(pdcntAll.value.map((p:any)=>p.fileType).filter(Boolean))];
  console.log(`[更新属性] PDCNT 已配置的 FileType:`, pdcntTypes);

  const mappings=pdcntAll.value.filter((p:any)=>p.fileType?.toUpperCase()===ext);
  console.log(`[更新属性] 匹配到 ${mappings.length} 条 PDCNT 映射`, mappings.map((m:any)=>({fileAttr:m.fileAttr,docAttr:m.docAttr,partAttr:m.partAttr,partVerAttr:m.partVerAttr})));

  if(mappings.length===0){
    ElMessage.warning(`PDCNT 未配置文件类型 "${ext}" 的属性映射\n已配置的类型: ${pdcntTypes.join(', ')||'无'}`);
    return;
  }

  // 5. 诊断：ACLN 列名
  const pdflCols=aclnColumns.value['PDDFL']||[];
  const pmatCols=aclnColumns.value['PDMAT']||[];
  const pmveCols=aclnColumns.value['PDMVE']||[];
  console.log(`[更新属性] ACLN列数: PDDFL=${pdflCols.length}, PDMAT=${pmatCols.length}, PDMVE=${pmveCols.length}`);

  // 6. 计算字段更新
  const updates:{column:string,value:string}[]=[];
  for(const m of mappings){
    if(!m.fileAttr||!fileAttrs[m.fileAttr]) continue;
    const val=fileAttrs[m.fileAttr];
    if(!val) continue;

    if(row.objectClass==='PDDFL'){
      if(m.docAttr&&pdflCols.some((c:string)=>c.toLowerCase()===m.docAttr.toLowerCase())){
        updates.push({column:m.docAttr,value:val});
      }else{
        console.log(`[更新属性] PDDFL ACLN未找到列: ${m.docAttr}, 可用列:`, pdflCols.slice(0,5));
      }
    }else if(row.objectClass==='PDMAT'){
      if(m.partAttr&&pmatCols.some((c:string)=>c.toLowerCase()===m.partAttr.toLowerCase())){
        updates.push({column:m.partAttr,value:val});
      }else{
        console.log(`[更新属性] PDMAT ACLN未找到列: ${m.partAttr}`);
      }
      if(m.partVerAttr&&pmveCols.some((c:string)=>c.toLowerCase()===m.partVerAttr.toLowerCase())){
        updates.push({column:'PV_'+m.partVerAttr,value:val});
      }else{
        console.log(`[更新属性] PDMVE ACLN未找到列: ${m.partVerAttr}`);
      }
    }
  }
  console.log(`[更新属性] 计算得到 ${updates.length} 个字段更新`, updates);

  if(updates.length===0){
    ElMessage.warning('未找到可更新的属性映射，请打开浏览器控制台(F12)查看详细诊断信息');
    return;
  }

  // 7. 确认并提交
  try{
    await ElMessageBox.confirm(
      `确定更新 "${row.objectName}" 的属性？\n将更新 ${updates.length} 个字段`,
      '更新属性',{type:'info'}
    );
  }catch{return;}

  const r = await http.request<any>('post', `/api/PDMWORK/${workId}/update-properties`, {
    data: { objectClass: row.objectClass, objectId: row.objectId, updates }
  });
  if(r.code===200){
    ElMessage.success(`属性更新成功，已更新 ${r.data?.updated||0} 个字段`);
    await loadPlmMaps();
    refreshPlmObjectsOnTree();
  }else{
    ElMessage.error(r.message||'属性更新失败');
  }
}

// ====== 导入结构（前端读取解析 → 存入组件状态，不持久化到后端） ======

async function handleImportStructure(row:any){
  // 1. 确保结构文件已加载
  if(!await ensureStructureLoaded()) return;
  // 2. 构建结构树
  const tree=buildStructureTree(structureContent.value);
  if(tree.length===0){ElMessage.warning('未能解析结构树');return;}
  // 3. 查找当前对象关联的文件名
  let rootFileName='';
  if(row.objectClass==='PDDFL'){
    rootFileName=row.objectName||'';
  }else if(row.objectClass==='PDMAT'){
    const ptd=Object.values(ptdByDoc).flat().find((t:any)=>
      t.pdmatId===row.objectId && t.pdmatVersion===row.objectVersion
    );
    const doc=docById[ptd?.pddflId];
    rootFileName=doc?.fileName||'';
  }
  if(!rootFileName){ElMessage.error('未找到关联的装配文件');return;}
  // 4. 在结构树中查找根节点
  const rootNode=findStructureNode(tree,rootFileName);
  if(!rootNode){ElMessage.warning(`结构树中未找到: ${rootFileName}`);return;}
  if(rootNode.children.length===0){ElMessage.warning('该装配没有子组件');return;}
  // 5. 递归构建 BOM 导入节点（传入根节点出现次数作为 parentCount）
  const children=buildBomImportNodes(rootNode.children, row.objectClass, rootNode.count);
  if(children.length===0){ElMessage.warning('未找到可导入的子组件（需先创建对应的文档/零部件对象）');return;}
  // 6. 确认并提交
  try{
    await ElMessageBox.confirm(
      `确定导入 "${rootFileName}" 的BOM结构？\n将导入 ${children.length} 个直接子组件`,
      '导入结构',{type:'info'}
    );
  }catch{return;}
  const r=await http.request<any>('post','/api/PDBOM/import-tree',{data:{
    objectClass: row.objectClass,
    objectId: String(row.objectId),
    objectVersion: row.objectVersion||'A1.0',
    children
  }});
  if(r.code===200){
    ElMessage.success(`BOM结构导入成功，共 ${r.data?.count||0} 条记录`);
  }else{
    ElMessage.error(r.message||'导入失败');
  }
}

async function onStructureFileSelected(e:Event){
  const input=e.target as HTMLInputElement;
  const file=input.files?.[0];
  if(!file) return;
  try{
    const buf=await file.arrayBuffer();
    let text=new TextDecoder('utf-8').decode(buf);
    if(text.includes('�')){text=new TextDecoder('gbk').decode(buf);}
    if(!text.trim()){ElMessage.warning('文件内容为空');return;}
    const parsed=parseStructureContent(text);
    if(Object.keys(parsed).length===0){ElMessage.warning('未能解析到有效的结构数据，请检查文件格式');return;}
    structureContent.value=text;
    const fileNames=Object.keys(parsed);
    ElMessage.success(`结构文件已导入，解析到 ${fileNames.length} 个文件：${fileNames.slice(0,5).join(', ')}${fileNames.length>5?'...':''}`);
  }catch(e:any){
    ElMessage.error('读取文件失败：'+(e?.message||''));
  }
  input.value='';
}

// 检入/检出/撤销检出
const canCheckIn=computed(()=>selectedObjRows.value.length>0&&selectedObjRows.value.every((r:any)=>r.checkoutStatus==='检出'));
const canCheckOut=computed(()=>selectedObjRows.value.length>0&&selectedObjRows.value.every((r:any)=>r.checkoutStatus!=='检出'));
const canUndoCheckOut=computed(()=>selectedObjRows.value.length>0&&selectedObjRows.value.every((r:any)=>r.checkoutStatus==='检出'));
function buildOpReq(){
  const ddfLIDS:number[]=[],dmatPIDS:number[]=[];
  selectedObjRows.value.forEach((r:any)=>{
    if(r.objectClass==='PDDFL') ddfLIDS.push(r.objectId);
    else if(r.objectClass==='PDMAT') dmatPIDS.push(r.objectId);
  });
  return {ddfLIDS,dmatPIDS,operationDesc:''};
}
async function handleCheckIn(){
  try{await ElMessageBox.confirm(`确认检入 ${selectedObjRows.value.length} 个对象？`,'检入确认',{type:'info'});}catch{return;}
  const r=await http.request<any>('post','/api/PDMOperation/check-in',{data:buildOpReq()});
  if(r.code===200){ElMessage.success('检入成功');await loadPlmMaps();refreshPlmObjectsOnTree();}
  else ElMessage.error(r.message||'检入失败');
}
async function handleCheckOut(){
  try{await ElMessageBox.confirm(`确认检出 ${selectedObjRows.value.length} 个对象？`,'检出确认',{type:'info'});}catch{return;}
  const r=await http.request<any>('post','/api/PDMOperation/check-out',{data:buildOpReq()});
  if(r.code===200){ElMessage.success('检出成功');await loadPlmMaps();refreshPlmObjectsOnTree();}
  else ElMessage.error(r.message||'检出失败');
}
async function handleUndoCheckOut(){
  try{await ElMessageBox.confirm(`确认撤销 ${selectedObjRows.value.length} 个对象的检出？`,'撤销检出',{type:'warning'});}catch{return;}
  const r=await http.request<any>('post','/api/PDMOperation/cancel-check-out',{data:buildOpReq()});
  if(r.code===200){ElMessage.success('撤销检出成功');await loadPlmMaps();refreshPlmObjectsOnTree();}
  else ElMessage.error(r.message||'撤销检出失败');
}

function buildObjOpDto(pddirId:number){
  const objectIds = selectedObjRows.value.map((r:any)=>({
    objectClass: r.objectClass, objectId: r.objectId,
    objectVersion: r.objectVersion||'A1.0'
  }));
  return { pddirId, objectIds };
}
function handleMoveObjects(){
  if(!selectedObjRows.value.length){ElMessage.warning('请先勾选对象');return;}
  openDirPicker('moveObjects');
}
function handleCopyObjects(){
  if(!selectedObjRows.value.length){ElMessage.warning('请先勾选对象');return;}
  openDirPicker('copyObjects');
}
function handleChangeStorage(){
  if(!selectedObjRows.value.length){ElMessage.warning('请先勾选对象');return;}
  openDirPicker('changeStorage');
}

function onFileClick(data:any){
  if(!data||data.type==='dir') return;
  selectedFile.value=data;
}

async function onFilesSelected(uploadFile:any){
  const files=Array.isArray(uploadFile)?uploadFile:[uploadFile];
  const destSubPath=getUploadDest();
  const fd=new FormData();
  files.forEach((f:any)=>fd.append('files',f.raw));
  if(destSubPath) fd.append('subPath',destSubPath);
  const r=await http.request<any>("post",`/api/PDMWORK/${workId}/files`,{data:fd,headers:{"Content-Type":"multipart/form-data"}});
  if(r.code===200){ElMessage.success(`已上传 ${files.length} 个文件`);refreshFileTree();}
  else ElMessage.error(r.message||"上传失败");
}
async function onFolderSelected(e:Event){
  const input=e.target as HTMLInputElement;
  const files=input.files; if(!files||!files.length) return;
  const destSubPath=getUploadDest();
  const fd=new FormData();
  for(let i=0;i<files.length;i++){
    const f=files[i];
    // 保留相对路径
    const relPath=(f as any).webkitRelativePath||f.name;
    fd.append('files',f,relPath);
  }
  if(destSubPath) fd.append('subPath',destSubPath);
  const r=await http.request<any>("post",`/api/PDMWORK/${workId}/files/folder`,{data:fd,headers:{"Content-Type":"multipart/form-data"}});
  if(r.code===200){ElMessage.success(`已上传文件夹`);refreshFileTree();}
  else ElMessage.error(r.message||"上传失败");
  input.value='';
}
function getUploadDest():string{
  // 勾选了文件夹则传到该文件夹下，否则传到根目录
  for(const key of checkedSet.value){
    const node=fileTreeRef.value?.getNode(key);
    if(node?.data?.type==='dir') return node.data.subPath;
  }
  return '';
}

function refreshFileTree(keepChecked?:boolean){
  if(!keepChecked) checkedSet.value=new Set();
  treeVisible.value=false;
  treeKey.value++;
  nextTick(()=>{ treeVisible.value=true; });
}

// 仅刷新指定节点的父目录（重命名后保持树展开）
function reloadParentChildren(row:any){
  const subPath=row.subPath||'';
  const idx=subPath.lastIndexOf('/');
  const parentKey=idx>0?subPath.substring(0,idx):'';
  checkedSet.value.delete(subPath);
  if(parentKey){
    const pn=fileTreeRef.value?.getNode(parentKey);
    if(pn){pn.loaded=false;pn.childNodes=[];pn.expanded=false;nextTick(()=>pn.expand());}
  }else{
    fileTree.value=[];
  }
}

// 文件操作
const showRenameDialog=ref(false);
const renameTarget=ref<any>(null);
const renameNewName=ref('');

function openRenameDialog(row:any){
  renameTarget.value=row;
  renameNewName.value=row.name;
  showRenameDialog.value=true;
}

async function handleRename(){
  if(!renameNewName.value||renameNewName.value===renameTarget.value?.name){showRenameDialog.value=false;return;}
  const subPath=renameTarget.value.subPath||'';
  // 父目录 = subPath 去掉最后一级文件名
  const parentPath=subPath.includes('/')?subPath.substring(0,subPath.lastIndexOf('/')):'';
  const r=await http.request<any>("put",`/api/PDMWORK/${workId}/files/rename`,{
    data:{oldName:renameTarget.value.name,newName:renameNewName.value,isDir:renameTarget.value.type==='dir',subPath:parentPath||undefined}
  });
  if(r.code===200){ElMessage.success('重命名成功');showRenameDialog.value=false;reloadParentChildren(renameTarget.value);}
  else ElMessage.error(r.message||'重命名失败');
}

async function handleDeleteFile(row:any){
  const isDir=row.type==='dir';
  const typeName=isDir?'文件夹':'文件';
  try{
    await ElMessageBox.confirm(`确定删除${typeName} "${row.name}"？此操作不可恢复。`,'删除确认',{type:'warning',confirmButtonText:'确定删除',cancelButtonText:'取消'});
  }catch{return;}
  try{
    const p=row.subPath||row.name;
    const r=await http.get<any>(`/api/PDMWORK/${workId}/files/delete?path=${encodeURIComponent(p)}&isDir=${isDir}`);
    if(r.code===200){
      ElMessage.success('已删除：'+row.name);
      checkedSet.value.delete(row.subPath);  // 从勾选集移除
      fileTreeRef.value?.remove(row.subPath); // 仅移除节点，树保持展开
    }else{
      let msg=r.message||'删除失败';
      if(msg.includes('being used')||msg.includes('used by another')) msg='文件被其他程序占用，请关闭占用程序后重试';
      else if(msg.includes('access')) msg='无权限删除，请检查文件是否只读或被占用';
      ElMessage.error(msg);
    }
  }catch(e:any){ElMessage.error('删除异常：'+(e?.message||''));}
}

async function handleOpenFile(row:any){
  const subPath=row.subPath||'';
  const parentPath=subPath.includes('/')?subPath.substring(0,subPath.lastIndexOf('/')):'';
  const params:any={name:row.name};
  if(parentPath) params.subPath=parentPath;
  const r=await http.get<any>(`/api/PDMWORK/${workId}/files/open`,{params});
  if(r.code===200) ElMessage.success('已在本地程序打开：'+row.name);
  else ElMessage.error(r.message||'打开失败');
}

async function handleCreateDoc(){
  if(!checkedFiles.value.length){ElMessage.warning('请勾选文件');return;}
  const names=checkedFiles.value.map(f=>f.subPath||f.name);
  const r=await http.request<any>("post",`/api/PDMWORK/${workId}/create-docs`,{data:{fileNames:names}});
  if(r.code===200){
    const ok=r.data.results.filter((x:any)=>x.success).length;
    const fails=r.data.results.filter((x:any)=>!x.success);
    if(fails.length) fails.forEach((f:any)=>ElMessage.error(f.fileName+': '+f.error));
    ElMessage.success(`创建成功${ok}个`+(fails.length>0?`，失败${fails.length}个`:''));
    // 自动更新属性（ASYS AllowImportFileAttr=1 时）→ 先更新 DB，再重载前端映射
    for(const item of r.data.results){
      if(item.success&&item.dflId) await autoUpdateFromStructure(item.fileName,'PDDFL',item.dflId);
    }
    await loadPlmMaps();
    if(fileFilter.value==='all'){
      refreshPlmObjectsOnTree();
    } else {
      refreshFileTree(true);
    }
  }else ElMessage.error(r.message||"创建失败");
}
async function handleCreatePart(){
  if(!checkedFiles.value.length){ElMessage.warning('请勾选文件');return;}
  if(work.value.objectClass!=='PDMAT'){ElMessage.warning('该工作区不是零部件工作区');return;}
  const names=checkedFiles.value.map(f=>f.subPath||f.name);
  const r=await http.request<any>("post",`/api/PDMWORK/${workId}/create-parts`,{data:{fileNames:names}});
  if(r.code===200){
    const ok=r.data.results.filter((x:any)=>x.success).length;
    const fails=r.data.results.filter((x:any)=>!x.success);
    if(fails.length) fails.forEach((f:any)=>ElMessage.error(f.fileName+': '+f.error));
    ElMessage.success(`创建成功${ok}个`+(fails.length>0?`，失败${fails.length}个`:''));
    // 自动更新属性（ASYS AllowImportFileAttr=1 时）→ 先更新 DB，再重载前端映射
    for(const item of r.data.results){
      if(item.success&&item.dmatpId) await autoUpdateFromStructure(item.fileName,'PDMAT',item.dmatpId);
    }
    await loadPlmMaps();
    if(fileFilter.value==='all'){
      refreshPlmObjectsOnTree(); // 就地更新，不重建树
    } else {
      refreshFileTree(true); // 过滤器激活时重建树以应用过滤
    }
  }else ElMessage.error(r.message||"创建失败");
}

async function loadPlmMaps(){
  const [docR,partMatR,ptdR,dirobjR]=await Promise.all([
    http.get<any>("/api/PDDFL?pageSize=9999"),
    http.get<any>("/api/PDMAT?pageSize=9999"),
    http.get<any>("/api/PDPTD?pageSize=9999"),
    http.get<any>("/api/PDDIROBJ?pageSize=99999")
  ]);
  if(docR.code===200){Object.keys(docMap).forEach(k=>delete docMap[k]);Object.keys(docById).forEach(k=>delete docById[Number(k)]);(docR.data.items||[]).forEach((d:any)=>{docMap[d.fileName]=d;docById[d.id]=d;});}
  if(partMatR.code===200){Object.keys(partById).forEach(k=>delete partById[Number(k)]);(partMatR.data.items||[]).forEach((p:any)=>{partById[p.id]=p;});}
  if(ptdR.code===200){Object.keys(ptdByDoc).forEach(k=>delete ptdByDoc[Number(k)]);(ptdR.data.items||[]).forEach((t:any)=>{if(t.pddflId){if(!ptdByDoc[t.pddflId])ptdByDoc[t.pddflId]=[];ptdByDoc[t.pddflId].push(t);}});}
  if(dirobjR.code===200){Object.keys(dirObjMap).forEach(k=>delete dirObjMap[k]);(dirobjR.data.items||[]).forEach((r:any)=>{
    const key=`${r.objectClass}_${r.objectId}`;
    if(!dirObjMap[key]) dirObjMap[key]=r.pddirId;
  });}
}

onMounted(() => {
  loadWork();
  // 注册标签页，使其可以在顶部标签栏中关闭和保持缓存
  const currentRoute = router.currentRoute.value;
  currentRoute.name = "WorkSpaceDetail";
  currentRoute.meta.keepAlive = true;
  handleAliveRoute({ name: "WorkSpaceDetail" } as any, "add");
  const tagStore = useMultiTagsStoreHook();
  if (!tagStore.multiTags.some((t: any) => t.path === currentRoute.path)) {
    const workName = (currentRoute.query.workName as string) || "";
    tagStore.handleTags("push", {
      path: currentRoute.path,
      query: currentRoute.query,
      name: "WorkSpaceDetail",
      meta: { ...currentRoute.meta, title: workName || "工作区详情", keepAlive: true }
    });
  }
});
</script>

<style scoped>
/* ====== 基础样式 ====== */
.workspace-detail-container{padding:16px}.mb-4{margin-bottom:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.items-center{align-items:center}.gap-2{gap:8px}
.text-lg{font-size:18px}.text-base{font-size:16px}.font-medium{font-weight:500}
.edit-form-grid{display:flex;flex-wrap:nowrap;gap:16px;align-items:center}
.text-sm{font-size:13px}.text-gray-500{color:#909399}
.dir-input{
  width:100%;height:32px;line-height:32px;padding:0 12px;
  border:1px solid #dcdfe6;border-radius:4px;cursor:pointer;
  background:#fff;display:flex;align-items:center;box-sizing:border-box;
}
.dir-input:hover{border-color:#409eff}
.dir-path{color:#303133;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;flex:1;cursor:pointer}
.dir-placeholder{color:#c0c4cc;flex:1;cursor:pointer}
.dir-clear{flex-shrink:0;width:18px;height:18px;line-height:18px;text-align:center;color:#909399;cursor:pointer;font-size:12px;border-radius:50%}
.dir-clear:hover{color:#f56c6c;background:#fef0f0}
.dir-selected-hint{margin-bottom:12px;padding:6px 12px;background:#ecf5ff;border-radius:4px;color:#409eff;font-size:13px}
.dir-selected-path{font-weight:600}
.dir-tree-item{cursor:pointer}
.dir-tree-category{color:#909399;cursor:default}

/* ====== 表单项样式优化 ====== */
.edit-form-grid{
  display:flex;
  flex-wrap:nowrap;
  gap:0;
  align-items:center;
}

.edit-form-grid .el-form-item{
  margin-bottom:0;
  flex:1;
  min-width:0;
}

.edit-form-grid .el-form-item.form-item-flex{
  display:flex;
  align-items:center;
}

.edit-form-grid .el-form-item :deep(.el-form-item__content){
  flex:1;
  min-width:0;
}

.edit-form-grid .el-select{
  width:100%;
}

/* 在小屏幕上调整布局 */
@media screen and (max-width: 1200px) {
  .edit-form-grid{
    flex-wrap:wrap;
    gap:12px;
  }
  .edit-form-grid .el-form-item{
    flex:1 1 calc(50% - 6px);
    min-width:calc(50% - 6px);
  }
  .edit-form-grid .el-form-item :deep(.el-form-item__content){
    width:100%;
  }
  .edit-form-grid .el-select{
    width:100%;
  }
}

/* 在更小的屏幕上调整标签宽度 */
@media screen and (max-width: 768px) {
  .edit-form-grid .el-form-item :deep(.el-form-item__label){
    width:70px;
    text-align:left;
    padding-right:8px;
  }
  .edit-form-grid .el-form-item{
    flex:1 1 100%;
    min-width:100%;
  }
}
.dir-input{
  width:100%;height:32px;line-height:32px;padding:0 12px;
  border:1px solid #dcdfe6;border-radius:4px;cursor:pointer;
  background:#fff;display:flex;align-items:center;box-sizing:border-box;
}
.dir-input:hover{border-color:#409eff}
.dir-path{color:#303133;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;flex:1;cursor:pointer}
.dir-placeholder{color:#c0c4cc;flex:1;cursor:pointer}
.dir-clear{flex-shrink:0;width:18px;height:18px;line-height:18px;text-align:center;color:#909399;cursor:pointer;font-size:12px;border-radius:50%}
.dir-clear:hover{color:#f56c6c;background:#fef0f0}
.dir-selected-hint{margin-bottom:12px;padding:6px 12px;background:#ecf5ff;border-radius:4px;color:#409eff;font-size:13px}
.dir-selected-path{font-weight:600}
.dir-tree-item{cursor:pointer}
.dir-tree-category{color:#909399;cursor:default}

/* ====== 目录选择弹窗样式 ====== */
:deep(.el-dialog){
  margin:0 auto;
  display:flex;
  flex-direction:column;
  height:80vh;
  max-height:600px;
}

:deep(.el-dialog__header){
  padding:15px 20px;
  border-bottom:1px solid #e4e7ed;
  flex-shrink:0;
}

:deep(.el-dialog__body){
  flex:1;
  overflow:auto;
  padding:20px;
}

:deep(.el-dialog__footer){
  padding:15px 20px;
  border-top:1px solid #e4e7ed;
  flex-shrink:0;
}

/* 目录树容器：自适应高度，超出显示滚动条 */
.dir-tree-container{
  height:400px;
  overflow-y:auto;
  border:1px solid #e4e7ed;
  border-radius:4px;
  padding:8px;
}

/* 弹窗中的树节点样式 */
.dir-tree-container :deep(.el-tree){
  background:transparent;
}

.dir-tree-container :deep(.el-tree-node__content){
  height:32px;
  align-items:center;
}

.dir-tree-container :deep(.el-tree-node__label){
  font-size:14px;
}

.dir-tree-container :deep(.el-tree-node.is-expanded>.el-tree-node__content .el-tree-node__expand-icon){
  transform:rotate(90deg);
}


/* ====== 左右布局：填充剩余空间 ====== */
.content-row{
  display:flex;
  flex:1;
  min-height:0;
  gap:16px;
}

/* ====== 文件列表卡片：固定宽度，内部滚动 ====== */
.file-list-card{
  flex-shrink:0;
  width:420px;
  display:flex;
  flex-direction:column;
  border:1px solid #e4e7ed;
  border-radius:4px;
  overflow:hidden;
}

.file-list-card :deep(.el-card__header){
  padding:12px;
  border-bottom:1px solid #e4e7ed;
  flex-shrink:0;
}

.file-list-card :deep(.el-card__body){
  flex:1;
  overflow:auto;
  min-height:0;
  padding:0;
}

/* ====== 关联对象卡片：flex-1，内部滚动 ====== */
.assoc-objects-card{
  flex:1;
  min-width:0;
  display:flex;
  flex-direction:column;
  border:1px solid #e4e7ed;
  border-radius:4px;
  overflow:hidden;
}

.assoc-objects-card :deep(.el-card__header){
  padding:12px;
  border-bottom:1px solid #e4e7ed;
  flex-shrink:0;
}

.assoc-objects-card :deep(.el-card__body){
  flex:1;
  overflow:auto;
  min-height:0;
  padding:12px;
}

/* ====== 拖拽分隔条 ====== */
.splitter-bar{
  width:5px;
  cursor:col-resize;
  align-self:stretch;
  flex-shrink:0;
  background:transparent;
  transition:background .2s;
  margin-top:16px;
  position:relative;
}

.splitter-bar:hover{
  background:#409eff;
}

.splitter-bar:active{
  background:#409eff;
}

/* ====== 文件列表树样式 ====== */
/* 关键：让树节点容器撑开，允许两行显示 */
.file-list-card :deep(.el-tree-node__content){
  height:auto!important;
  min-height:32px;
  padding:1px 0;
  align-items:flex-start;
}

.file-list-card :deep(.el-tree-node__content>.el-tree-node__expand-icon){
  padding-top:4px;
}

/* 文件列表头部按钮紧凑 */
.file-header-actions{
  flex-wrap:wrap;
}

.file-header-actions .el-button{
  padding:4px 6px;
  min-width:auto;
}

/* ====== 文件树节点 2 行布局 ====== */
.file-tree-node-mini{
  width:100%;
}

.ftn-row1{
  display:flex;
  align-items:center;
  gap:4px;
  width:100%;
}

.ftn-row1 .file-tree-check{
  flex-shrink:0;
  margin:0;
}

.ftn-row1 .file-tree-icon{
  flex-shrink:0;
  width:16px;
  height:16px;
  display:flex;
  align-items:center;
  justify-content:center;
}

.ftn-row1 .file-icon-img{
  width:14px;
  height:14px;
  object-fit:contain;
}

.ftn-row1 .ftn-name{
  flex:1;
  overflow:hidden;
  text-overflow:ellipsis;
  white-space:nowrap;
  font-size:12px;
  min-width:0;
}

.ftn-row1 .ftn-size{
  flex-shrink:0;
  font-size:11px;
  color:#909399;
}

.ftn-row1 .el-tag{
  flex-shrink:0;
  margin-left:auto;
}

.ftn-row2{
  display:flex;
  align-items:center;
  justify-content:flex-end;
  gap:4px;
  padding-left:36px;
}

.ftn-row2 .ftn-status{
  flex-shrink:0;
}

.ftn-row2 .ftn-actions{
  display:flex;
  align-items:center;
  gap:0;
  flex-shrink:0;
  margin-left:4px;
}

.ftn-row2 .ftn-actions .el-button{
  padding:0 3px;
  font-size:11px;
}

/* ====== 旧样式保留兼容 ====== */
.file-tree-node{
  display:flex;
  align-items:center;
  width:100%;
  gap:6px;
}

.file-tree-check{
  flex-shrink:0;
  margin:0;
}

.file-tree-icon{
  flex-shrink:0;
  width:20px;
  height:20px;
  display:flex;
  align-items:center;
  justify-content:center;
}

.file-icon-img{
  width:18px;
  height:18px;
  object-fit:contain;
}

.file-tree-size{
  font-size:12px;
  color:#909399;
}

/* ====== 关联对象操作列 2 行布局 ====== */
.op-cell{
  display:flex;
  flex-wrap:wrap;
  gap:0 4px;
  justify-content:center;
}

.op-cell .el-button{
  height:22px;
  line-height:22px;
  padding:0 2px;
  font-size:12px;
}

/* ====== 表格样式优化 ====== */
.el-table{
  border:1px solid #e4e7ed;
  border-radius:4px;
}

.el-table :deep(.el-table__header){
  background-color:#f5f7fa;
}

.el-table :deep(.el-table__header-wrapper){
  background-color:#f5f7fa;
}

/* ====== 滚动条样式 ====== */
:deep(.el-scrollbar__bar){
  background-color:#e4e7ed !important;
}

:deep(.el-scrollbar__thumb){
  background-color:#c0c4cc !important;
  border-radius:4px;
}

:deep(.el-scrollbar__thumb:hover){
  background-color:#909399 !important;
}
</style>

