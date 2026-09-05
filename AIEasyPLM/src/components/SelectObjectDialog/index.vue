<template>
  <el-dialog :model-value="visible" title="选择对象" width="1000px" @update:model-value="$emit('update:visible',$event)" @open="init" :close-on-click-modal="false">
    <div class="mb-3">
      <el-input v-model="keyword" placeholder="搜索对象名称/编码..." clearable @keyup.enter="search" @clear="search" style="width:320px">
        <template #append><el-button @click="search">搜索</el-button></template>
      </el-input>
    </div>
    <div class="select-obj-body">
      <div class="select-obj-left">
        <div class="tree-search mb-2">
          <el-input v-model="treeFilter" placeholder="搜索目录..." clearable size="small" />
        </div>
        <el-tree ref="treeRef" :data="treeData" :props="{ label: 'dirName', children: 'children' }"
          node-key="id" :filter-node-method="filterNode" highlight-current :default-expanded-keys="defaultExpandedKeys"
          :indent="12" @node-click="onNodeClick" size="small" />
      </div>
      <div class="select-obj-right">
        <el-table ref="tableRef" v-loading="loading" :data="list" border stripe size="small"
          @selection-change="onSelect">
          <el-table-column type="selection" width="40" />
          <el-table-column type="index" label="#" width="40" />
          <el-table-column v-for="col in columns" :key="col.columnname" :prop="col.columnname"
            :label="col.chname" :min-width="col.colwidth||100" show-overflow-tooltip>
            <template #default="{ row }">
              <el-tag v-if="col.columnname==='checkoutStatus'" size="small" :type="row.checkoutStatus?'warning':'success'">{{ row.checkoutStatus?'检出':'检入' }}</el-tag>
              <el-tag v-else-if="col.columnname==='state'" size="small" type="info">{{ stateMap[row.state]||row.state||'-' }}</el-tag>
              <el-tag v-else-if="col.columnname==='objectClass'" size="small" :type="row.objectClass==='PDDFL'?'primary':row.objectClass==='PDMAT'?'warning':'info'">
                {{ row.objectClass==='PDDFL'?'文档':row.objectClass==='PDMAT'?'零部件':row.objectClass||'-' }}
              </el-tag>
              <span v-else-if="col.columnname==='objectType'">{{ (row.objectClass==='PDDFL'?ddclNameMap[row.objectType]:partClassMap[row.objectType])||row.objectType||'-' }}</span>
              <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
              <span v-else-if="isDateCol(col.columnname)&&row[col.columnname]">{{ row[col.columnname]?.split('T')[0] }}</span>
              <span v-else>{{ row[col.columnname] ?? '' }}</span>
            </template>
          </el-table-column>
        </el-table>
        <div class="mt-2 flex justify-end">
          <el-pagination v-model:current-page="page" v-model:page-size="pageSize"
            :page-sizes="[20,50,100]" :total="total" layout="total,sizes,prev,pager,next,jumper"
            @size-change="loadList" @current-change="loadList" small />
        </div>
      </div>
    </div>
    <template #footer>
      <el-button @click="$emit('update:visible',false)">取消</el-button>
      <el-button type="primary" :disabled="selected.length===0" @click="handleConfirm">
        确定添加({{ selected.length }})
      </el-button>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
defineOptions({ name: "SelectObjectDialog" });
import { ref, watch, computed } from "vue";
import { http } from "@/utils/http";
import { toCamelKeys } from "@/utils/camelCase";

const props = defineProps<{ visible: boolean; excludeObjectIds?: number[]; objectClass?: string }>();
const emit = defineEmits<{ "update:visible": [v: boolean]; confirm: [items: any[]] }>();

const treeRef = ref();
const treeFilter = ref("");
const treeData = ref<any[]>([]);
const defaultExpandedKeys = ref<(string|number)[]>([]);
const currentNode = ref<any>(null);
const list = ref<any[]>([]);
const loading = ref(false);
const page = ref(1);
const pageSize = ref(20);
const total = ref(0);
const columns = ref<any[]>([]);
const selected = ref<any[]>([]);
const keyword = ref("");

const ausrMap = ref<Record<string, string>>({});
const stateMap = ref<Record<string, string>>({});
const ddclNameMap = ref<Record<string, string>>({});
const partClassMap = ref<Record<string, string>>({});
const dateFields = new Set(["createDate", "updateDate", "CreateDate", "UpdateDate"]);
function isDateCol(n: string) { return dateFields.has(n); }

watch(treeFilter, (v) => treeRef.value?.filter(v));
function filterNode(val: string, data: any) {
  if (!val) return true;
  return (data.dirName || '').toLowerCase().includes(val.toLowerCase());
}

async function init() {
  keyword.value = "";
  treeFilter.value = "";
  selected.value = [];
  list.value = [];
  currentNode.value = null;
  await Promise.all([loadTree(), loadColumns(), loadMaps()]);
}

async function loadMaps() {
  const [ausrR, stateR, ddclR, partR] = await Promise.all([
    http.get<any>("/api/AUSR?pageSize=9999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=PDM生命周期状态"),
    http.get<any>("/api/DDCL?pageSize=999"),
    http.get<any>("/api/ADIC?pageSize=500&dicClass=零部件分类"),
  ]);
  if (ausrR.code === 200) { const m: any = {}; (ausrR.data.items||[]).forEach((u:any) => m[u.account]=u.accountName||u.account); ausrMap.value = m; }
  if (stateR.code === 200) { const m: any = {}; (stateR.data.items||[]).forEach((d:any) => m[d.dicCode]=d.dicName); stateMap.value = m; }
  if (ddclR.code === 200) { const m: any = {}; (ddclR.data.items||[]).forEach((d:any) => m[d.fileClassCode]=d.fileClassName); ddclNameMap.value = m; }
  if (partR.code === 200) { const m: any = {}; (partR.data.items||[]).forEach((d:any) => m[d.dicCode]=d.dicName); partClassMap.value = m; }
}

async function loadTree() {
  try {
    const [adicR, pddirR] = await Promise.all([
      http.get<any>("/api/ADIC?pageSize=500&dicClass=文件夹类型"),
      http.get<any>("/api/PDDIR?pageSize=9999")
    ]);
    const categories = (adicR.code === 200 ? (adicR.data?.items || []) : [])
      .filter((c: any) => c.dicCode !== 'PDM_FOLDERTYPE7');
    const allDirs: any[] = pddirR.code === 200 ? (pddirR.data?.items || []) : [];
    const dirMap = new Map<number, any>();
    allDirs.forEach(d => dirMap.set(d.id, { ...d }));

    const attachChildren = (parentId: number): any[] => {
      const children: any[] = [];
      allDirs.forEach(d => {
        if (d.pId === parentId) {
          const node = dirMap.get(d.id)!;
          node.children = attachChildren(d.id);
          children.push(node);
        }
      });
      children.sort((a, b) => a.id - b.id);
      return children;
    };

    const tree: any[] = [];
    for (const cat of categories) {
      const roots = allDirs.filter(d => d.folderType === cat.dicCode && (!d.pId || d.pId === 0));
      if (roots.length === 0) continue;
      const children = roots.map(r => {
        const node = dirMap.get(r.id)!;
        node.children = attachChildren(r.id);
        return node;
      });
      children.sort((a, b) => a.id - b.id);
      tree.push({ id: 'cat_' + cat.dicCode, dirName: cat.dicName || cat.dicCode, children });
    }
    treeData.value = tree;
    // 默认展开第一个一级节点
    if (tree.length > 0) defaultExpandedKeys.value = [tree[0].id];
  } catch { treeData.value = []; }
}

async function loadColumns() {
  try {
    const r = await http.get<any>("/api/ACLN", { params: { pageSize: 500, tableName: "PDDIROBJVIEW" } });
    if (r.code === 200) {
      columns.value = (r.data.items || []).filter((c: any) => c.isvisable)
        .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0))
        .map((c: any) => ({
          ...c,
          columnname: ((c.columnname || "")[0]?.toLowerCase() + (c.columnname || "").slice(1)) || "",
          chname: c.chname || ""
        }));
    }
  } catch { columns.value = []; }
}

async function onNodeClick(data: any) {
  if (String(data.id).startsWith('cat_')) { currentNode.value = null; return; }
  currentNode.value = data;
  page.value = 1;
  await loadList();
}

async function search() { currentNode.value = null; page.value = 1; await loadList(); }

async function loadList() {
  loading.value = true;
  try {
    const params: any = { page: page.value, pageSize: pageSize.value };
    if (currentNode.value) params.pddirId = currentNode.value.id;
    if (keyword.value) params.keyword = keyword.value;
    if (props.objectClass) params.objectClass = props.objectClass;
    const r = await http.get<any>("/api/PDDIROBJVIEW", { params });
    if (r.code === 200) {
      let items = (r.data.items || []).map(toCamelKeys);
      // 排除已选对象
      if (props.excludeObjectIds?.length) {
        const excludeSet = new Set(props.excludeObjectIds);
        items = items.filter((x: any) => !excludeSet.has(x.objectId));
      }
      list.value = items;
      total.value = items.length; // PDDIROBJVIEW 可能不支持分页 total，用实际数量
    }
  } catch { list.value = []; }
  finally { loading.value = false; }
}

function onSelect(rows: any[]) { selected.value = rows; }

function handleConfirm() {
  emit("confirm", selected.value);
}
</script>

<style scoped>
.mb-3 { margin-bottom: 12px; }
.mb-2 { margin-bottom: 8px; }
.mt-2 { margin-top: 8px; }
.flex { display: flex; }
.justify-end { justify-content: flex-end; }
.select-obj-body { display: flex; gap: 12px; height: 500px; overflow: hidden; }
.select-obj-left { width: 240px; min-width: 240px; overflow: hidden; border: 1px solid #e4e7ed; border-radius: 4px; padding: 8px; display: flex; flex-direction: column; }
.select-obj-left :deep(.el-tree) { flex: 1; overflow: auto; }
.tree-search { flex-shrink: 0; }
.select-obj-right { flex: 1; overflow: auto; display: flex; flex-direction: column; }
</style>
