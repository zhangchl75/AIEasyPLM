<template>
  <div class="p-4">
    <!-- 工作区信息（可编辑） -->
    <el-card shadow="never" class="mb-4">
      <template #header>
        <div class="flex justify-between items-center">
          <span class="text-lg font-medium">工作区：{{ work.workName }}</span>
          <el-tag size="small">{{ work.objectClass==='PDMAT'?'零部件工作区':'文档工作区' }}</el-tag>
        </div>
      </template>
      <el-form :model="work" label-width="100px" class="edit-form-grid">
        <el-form-item label="文档分类">
          <el-select v-model="work.documentClass" clearable @change="saveWork" style="width:100%">
            <el-option v-for="d in ddclList" :key="d.fileClassCode" :label="d.fileClassName" :value="d.fileClassCode" />
          </el-select>
        </el-form-item>
        <el-form-item label="零部件分类">
          <el-select v-model="work.partClass" clearable @change="saveWork" style="width:100%">
            <el-option v-for="(name,code) in dicMap.partClass" :key="code" :label="name" :value="code" />
          </el-select>
        </el-form-item>
        <el-form-item label="存储位置">
          <div class="dir-input">
            <span v-if="dirFullPath(work.storePosition)" class="dir-path" @click="openDirPicker('storePosition')">{{ dirFullPath(work.storePosition) }}</span>
            <span v-else class="dir-placeholder" @click="openDirPicker('storePosition')">点击选择目录</span>
            <span v-if="dirFullPath(work.storePosition)" class="dir-clear" @click.stop="clearDirField('storePosition')">✕</span>
          </div>
        </el-form-item>
        <el-form-item label="工作位置">
          <div class="dir-input">
            <span v-if="dirFullPath(work.workPosition)" class="dir-path" @click="openDirPicker('workPosition')">{{ dirFullPath(work.workPosition) }}</span>
            <span v-else class="dir-placeholder" @click="openDirPicker('workPosition')">点击选择目录</span>
            <span v-if="dirFullPath(work.workPosition)" class="dir-clear" @click.stop="clearDirField('workPosition')">✕</span>
          </div>
        </el-form-item>
      </el-form>
    </el-card>

    <!-- 目录选择弹窗 -->
    <el-dialog v-model="showDirPicker" title="选择目录" width="550px" @close="selectedDirNode=null">
      <div v-if="selectedDirNode" class="dir-selected-hint">
        已选择：<span class="dir-selected-path">{{ dirFullPath(String(selectedDirNode.id)) }}</span>
      </div>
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
      <template #footer>
        <el-button @click="showDirPicker=false">取消</el-button>
        <el-button type="primary" @click="confirmDirPicker">确定</el-button>
      </template>
    </el-dialog>

    <!-- 文件列表（树形） -->
    <el-card shadow="never" class="file-list-card">
      <template #header>
        <div class="flex justify-between items-center">
          <span class="text-base font-medium">文件列表</span>
          <div class="flex gap-2">
            <input ref="folderInput" type="file" webkitdirectory @change="onFolderSelected" style="display:none" />
            <el-upload :auto-upload="false" :show-file-list="false" multiple @change="onFilesSelected">
              <el-button type="primary" size="small">添加文件</el-button>
            </el-upload>
            <el-button size="small" @click="folderInput.click()">选择文件夹</el-button>
            <el-button type="success" size="small" :disabled="!checkedFiles.length" @click="handleCreateDoc">创建文档</el-button>
            <el-button type="warning" size="small" :disabled="!checkedFiles.length" @click="handleCreatePart">创建零部件</el-button>
            <el-dropdown trigger="click">
              <el-button size="small">更多 ▾</el-button>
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
      <el-tree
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
          <div class="file-tree-node">
            <el-checkbox
              :model-value="isNodeChecked(data)"
              :indeterminate="data.type==='dir' && !isNodeChecked(data) && hasCheckedDescendant(data)"
              @change="(v)=>toggleNodeCheck(data,v)"
              @click.stop
              class="file-tree-check"
            />
            <span class="file-tree-icon">
              <img v-if="data.type==='dir'" src="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath fill='%23e6a23c' d='M10 4H4c-1.1 0-2 .9-2 2v12c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2V8c0-1.1-.9-2-2-2h-8l-2-2z'/%3E%3C/svg%3E" class="file-icon-img" />
              <img v-else :src="`/api/DDTP/icon/${getExt(data.name)}`" class="file-icon-img" @error="onIconError" :title="fileTypeName(data)" />
            </span>
            <span>{{ data.name }}</span>
            <span class="file-tree-info">
              <template v-if="data.type==='dir'">
                <el-tag type="info" size="small">文件夹</el-tag>
              </template>
              <template v-else>
                <span class="file-tree-size">{{ formatSize(data.size) }}</span>
                <el-tag :type="(data.objects||[]).length?'success':'info'" size="small">{{ formatPlmStatus(data.objects) }}</el-tag>
              </template>
            </span>
            <span class="file-tree-actions">
              <el-button v-if="data.type!=='dir'" link type="primary" size="small" @click.stop="handleOpenFile(data)">打开</el-button>
              <el-button link type="warning" size="small" @click.stop="openRenameDialog(data)">重命名</el-button>
              <el-button link type="danger" size="small" @click.stop="handleDeleteFile(data)">删除</el-button>
            </span>
          </div>
        </template>
      </el-tree>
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
                  <el-dropdown-item divided @click="handleMoveObjects">移动对象</el-dropdown-item>
                  <el-dropdown-item @click="handleCopyObjects">复制对象</el-dropdown-item>
                </el-dropdown-menu>
              </template>
            </el-dropdown>
          </div>
        </div>
      </template>
      <el-table :data="currentObjects" border table-layout="fixed" @selection-change="s=>selectedObjRows=s">
        <template #empty><span style="color:#909399">暂未创建 PLM 对象</span></template>
        <el-table-column type="selection" width="40" />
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
          <template #default>{{ dirFullPath(work.workPosition)||work.workPosition||'-' }}</template>
        </el-table-column>
        <el-table-column label="操作" width="80" fixed="right">
          <template #default="{row}">
            <el-button link type="primary" size="small" @click="handleObjectDetail(row)">详细</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>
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
const partById:Record<number,any>={};
const ptdByDoc:Record<number,any[]>={};
const userNameMap = ref<Record<string,string>>({});
const ddclNameMap = ref<Record<string,string>>({});
const ddclList = ref<any[]>([]);
const stateMap = ref<Record<string,string>>({});
const dicMap = reactive<{partClass:Record<string,string>}>({partClass:{}});
const currentAccount = storageLocal().getItem<any>("user-info")?.username??"";
// 目录树
const showDirPicker = ref(false);
const dirPickerField = ref('');
const dirTreeRef = ref();
const dirTree = ref<any[]>([]);
const selectedDirNode = ref<any>(null);
const dirMap = new Map<string, any>();  // dirCode → PDDIR item
const idMap = new Map<number, any>();  // id → PDDIR item
const folderTypeMap = ref<Record<string,string>>({});
const ddtpMap = ref<Record<string,string>>({});
const initializing = ref(true);

async function loadWork(){
  initializing.value = true;
  const [wR,ddclR,partR,usrR,stR,pddirR,ftR,docR,partMatR,ptdR,ddtpR]=await Promise.all([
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
    http.get<any>("/api/DDTP?pageSize=9999")
  ]);
  if(ddclR.code===200){ddclList.value=ddclR.data.items||[];const m:Record<string,string>={};ddclList.value.forEach((d:any)=>m[d.fileClassCode]=d.fileClassName);ddclNameMap.value=m;}
  if(partR.code===200){const m:Record<string,string>={};partR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);dicMap.partClass=m;}
  if(stR.code===200){const m:Record<string,string>={};stR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);stateMap.value=m;}
  if(usrR.code===200){const m:Record<string,string>={};usrR.data.items.forEach((u:any)=>m[u.account]=u.accountName||u.account);userNameMap.value=m;}
  if(ftR.code===200){const m:Record<string,string>={};ftR.data.items.forEach((d:any)=>m[d.dicCode]=d.dicName);folderTypeMap.value=m;}
  // 构建 PLM 对象映射（一次加载，所有树节点复用）
  if(docR.code===200){(docR.data.items||[]).forEach((d:any)=>docMap[d.fileName]=d);}
  if(partMatR.code===200){(partMatR.data.items||[]).forEach((p:any)=>{partById[p.id]=p;});}
  if(ptdR.code===200){(ptdR.data.items||[]).forEach((t:any)=>{if(t.pddflId){if(!ptdByDoc[t.pddflId])ptdByDoc[t.pddflId]=[];ptdByDoc[t.pddflId].push(t);}});}
  // 构建 DDTP 扩展名→类型中文名映射
  if(ddtpR.code===200){const m:Record<string,string>={};(ddtpR.data.items||[]).forEach((d:any)=>{const sfx=(d.suffix||'').replace(/^\./,'').toLowerCase();if(sfx)m[sfx]=d.fileTypeCodeName||sfx.toUpperCase();});ddtpMap.value=m;}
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

function openDirPicker(field:string){
  dirPickerField.value=field;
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
}

function confirmDirPicker(){
  if(!selectedDirNode.value){ElMessage.warning('请先选择一个目录');return;}
  (work.value as any)[dirPickerField.value]=String(selectedDirNode.value.id);
  showDirPicker.value=false;
  saveWork();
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
  }else{resolve([]);}
}

function mapPlmObjects(fileName:string):any[]{
  const objects:any[]=[];
  const doc=docMap[fileName];
  if(doc){
    objects.push({
      objectClass:'PDDFL',objectId:doc.id,objectName:doc.fileName,objectCode:doc.fileNo,
      objectCategory:ddclNameMap.value[doc.fileClassCode]||doc.fileClassCode,
      objectVersion:doc.lastVersion||'A1.0',objectState:doc.state||'-',
      checkoutStatus:doc.checkoutStatus==false?'检入':'检出',groupCodeName:doc.dirCode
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
        checkoutStatus:p.checkoutStatus==false?'检入':'检出',groupCodeName:p.dirCode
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

function handleMoveObjects(){ElMessage.info('移动对象功能开发中');}
function handleCopyObjects(){ElMessage.info('复制对象功能开发中');}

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
  const expandedKeys:string[]=[];
  if(fileTreeRef.value?.store?.nodesMap){
    for(const n of fileTreeRef.value.store.nodesMap.values() as any){
      if(n.expanded&&n.data?.subPath) expandedKeys.push(n.data.subPath);
    }
  }
  treeKey.value++;
  nextTick(()=>{
    expandedKeys.forEach(k=>{
      const node=fileTreeRef.value?.getNode(k);
      if(node) node.expand();
    });
  });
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
    await loadPlmMaps();
    refreshPlmObjectsOnTree(); // 就地更新，不重建树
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
    await loadPlmMaps();
    refreshPlmObjectsOnTree(); // 就地更新，不重建树
  }else ElMessage.error(r.message||"创建失败");
}

async function loadPlmMaps(){
  const [docR,partMatR,ptdR]=await Promise.all([
    http.get<any>("/api/PDDFL?pageSize=9999"),
    http.get<any>("/api/PDMAT?pageSize=9999"),
    http.get<any>("/api/PDPTD?pageSize=9999")
  ]);
  if(docR.code===200){Object.keys(docMap).forEach(k=>delete docMap[k]);(docR.data.items||[]).forEach((d:any)=>docMap[d.fileName]=d);}
  if(partMatR.code===200){Object.keys(partById).forEach(k=>delete partById[Number(k)]);(partMatR.data.items||[]).forEach((p:any)=>{partById[p.id]=p;});}
  if(ptdR.code===200){Object.keys(ptdByDoc).forEach(k=>delete ptdByDoc[Number(k)]);(ptdR.data.items||[]).forEach((t:any)=>{if(t.pddflId){if(!ptdByDoc[t.pddflId])ptdByDoc[t.pddflId]=[];ptdByDoc[t.pddflId].push(t);}});}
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
.p-4{padding:16px}.mb-4{margin-bottom:16px}
.flex{display:flex}.justify-between{justify-content:space-between}.items-center{align-items:center}.gap-2{gap:8px}
.text-lg{font-size:18px}.text-base{font-size:16px}.font-medium{font-weight:500}
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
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
.text-sm{font-size:13px}.text-gray-500{color:#909399}
.file-list-card{margin-bottom:16px}
.file-list-card>:deep(.el-card__body){max-height:38vh;overflow:auto}
.assoc-objects-card>:deep(.el-card__body){max-height:calc(100vh - 420px);overflow:auto}
.file-tree-node{display:flex;align-items:center;width:100%;gap:6px}
.file-tree-check{flex-shrink:0;margin:0}
.file-tree-check-placeholder{width:14px;flex-shrink:0}
.file-tree-icon{flex-shrink:0;width:20px;height:20px;display:flex;align-items:center;justify-content:center}
.file-icon-img{width:18px;height:18px;object-fit:contain}
.file-tree-info{display:flex;align-items:center;gap:6px;margin-left:auto;flex-shrink:0}
.file-tree-size{font-size:12px;color:#909399}
.file-tree-actions{display:flex;align-items:center;gap:2px;flex-shrink:0;margin-left:8px}
</style>
