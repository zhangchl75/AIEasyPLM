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
import { ref, computed } from "vue";
import { ElMessage } from "element-plus";
import { http } from "@/utils/http";

const props = defineProps<{ visible: boolean; apiPrefix: string }>();
const emit = defineEmits<{ "update:visible": [v: boolean]; changed: [] }>();

const list = ref<any[]>([]);

// 从 apiPrefix 提取表名（如 /api/ADIC → ADIC）
const tableName = computed(() => {
  const seg = props.apiPrefix.split('/').pop() || '';
  return seg;
});

async function load() {
  try {
    // 直接查 ACLN 表，获取全部列（含 isvisable=0 的隐藏列）
    const r = await http.get<any>("/api/ACLN", { params: { tableName: tableName.value, pageSize: 500 } });
    if (r.code !== 200) return;
    const raw = r.data?.items || [];
    list.value = raw
      .map((c: any) => ({
        _raw: c, // 保留完整原始数据，用于 PUT 请求
        id: c.id || c.ID || c.Id || "",
        columnname: c.columnname || "",
        chname: c.chname || c.columnname || "",
        isvisable: c.isvisable ?? true,
        displayindex: c.displayindex ?? 0,
        isfix: c.isfix ?? false,
        isreadonly: c.isreadonly ?? false
      }))
      .sort((a: any, b: any) => (a.displayindex || 0) - (b.displayindex || 0));
  } catch { list.value = []; }
}

async function toggle(col: any) {
  const id = col.id;
  if (!id) return;
  const newVal = col.isvisable;
  const oldVal = !newVal;
  try {
    // 使用 PUT 发送完整原始数据（仅修改 isvisable），兼容 ADIC 等模块的 400 问题
    const payload = { ...col._raw, isvisable: newVal };
    await http.request("put", `/api/ACLN/${encodeURIComponent(id)}`, { data: payload });
    // 同步更新 _raw，保持数据一致
    if (col._raw) col._raw.isvisable = newVal;
    emit("changed");
  } catch (e: any) {
    col.isvisable = oldVal; // 失败时回滚开关状态
    const msg = e?.response?.data?.message || e?.response?.data?.title || e?.message || "请求错误";
    ElMessage.error("列设置保存失败：" + msg);
  }
}
</script>
