<template>
  <el-dialog :model-value="visible" title="列设置" width="600px" @update:model-value="$emit('update:visible',$event)" @open="load">
    <el-table :data="list" border stripe size="small">
      <el-table-column type="index" width="50" />
      <el-table-column prop="chname" label="中文名" width="130" />
      <el-table-column prop="columnname" label="列名" width="160" />
      <el-table-column prop="isvisable" label="显示" width="100">
        <template #default="{ row }">
          <el-switch v-model="row.isvisable" @change="toggle(row)" size="small" />
        </template>
      </el-table-column>
    </el-table>
    <template #footer>
      <el-button @click="$emit('update:visible',false)">关闭</el-button>
    </template>
  </el-dialog>
</template>

<script setup lang="ts">
defineOptions({ name: "ReColumnSetting" });
import { ref } from "vue";
import { http } from "@/utils/http";

const props = defineProps<{ visible: boolean; apiPrefix: string }>();
const emit = defineEmits<{ "update:visible": [v: boolean]; changed: [] }>();

const list = ref<any[]>([]);

async function load() {
  try {
    const r = await http.get<any>(`${props.apiPrefix}/table-config`);
    if (r.code !== 200) return;
    // 兼容 data 直接为数组、columns、items 三种返回格式，统一按 displayindex 排序
    const raw = Array.isArray(r.data) ? r.data : ((r.data?.columns) || (r.data?.items) || []);
    list.value = raw
      .map((c: any) => ({
        // 兼容 PascalCase (ColumnName) 和 camelCase (columnname)
        id: c.id || c.ID || c.Id || `${props.apiPrefix.split('/').pop()} ${c.columnname || c.columnName || c.ColumnName}`,
        columnname: c.columnname || c.columnName || c.ColumnName || "",
        chname: c.chname || c.chName || c.ChName || "",
        isvisable: c.isvisable ?? c.isVisable ?? c.IsVisable ?? true,
        displayindex: c.displayindex ?? c.displayIndex ?? c.DisplayIndex ?? 0,
        isfix: c.isfix ?? c.isFix ?? false,
        isreadonly: c.isreadonly ?? c.isReadonly ?? false
      }))
      .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0));
  } catch { list.value = []; }
}

async function toggle(col: any) {
  const id = col.id;
  if (!id) return;
  await http.request("patch", `/api/ACLN/${encodeURIComponent(id)}`, { data: { isvisable: col.isvisable } });
  emit("changed");
}
</script>
