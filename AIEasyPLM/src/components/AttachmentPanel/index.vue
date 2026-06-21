<template>
  <div class="attachment-panel">
    <div class="flex justify-between items-center mb-4">
      <span class="text-base font-medium">附件 ({{ attachments.length }})</span>
      <el-upload :auto-upload="false" :show-file-list="false" :before-upload="beforeUpload" @change="onFileSelect">
        <el-button type="primary" size="small">上传附件</el-button>
      </el-upload>
    </div>
    <el-table :data="attachments" size="small" v-if="attachments.length" border stripe>
      <el-table-column type="index" width="50" />
      <el-table-column prop="fileName" label="文件名" show-overflow-tooltip />
      <el-table-column prop="athDesc" label="说明" width="150" show-overflow-tooltip />
      <el-table-column prop="creator" label="上传人" width="120">
        <template #default="{ row }">{{ ausrMap[row.creator] || row.creator }}</template>
      </el-table-column>
      <el-table-column prop="createDate" label="日期" width="120">
        <template #default="{ row }">{{ row.createDate?.split('T')[0]??'' }}</template>
      </el-table-column>
      <el-table-column label="操作" width="140">
        <template #default="{ row }">
          <el-button link type="primary" size="small" @click="handlePreview(row)">预览</el-button>
          <el-button link type="primary" size="small" @click="handleDownload(row)">下载</el-button>
          <el-button link type="danger" size="small" @click="handleDelete(row)">删除</el-button>
        </template>
      </el-table-column>
    </el-table>
    <el-empty v-else description="暂无附件" />

    <!-- Upload Confirm Dialog -->
    <el-dialog v-model="showUploadDialog" title="上传附件" width="500px">
      <el-form label-width="80px">
        <el-form-item label="文件路径">
          <el-input :model-value="pendingFile?.name" readonly />
        </el-form-item>
        <el-form-item label="附件说明">
          <el-input v-model="uploadDesc" placeholder="请输入附件说明" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showUploadDialog=false">取消</el-button>
        <el-button type="primary" :loading="uploading" @click="doUpload">确认上传</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, watch } from "vue";
import { ElMessage } from "element-plus";
import { getToken } from "@/utils/auth";
import { http } from "@/utils/http";

const props = defineProps<{
  athClass: string;
  objectId: number;
  objectVersion?: string;
}>();

const attachments = ref<any[]>([]);
const ausrMap = ref<Record<string,string>>({});
const showUploadDialog = ref(false);
const uploading = ref(false);
const pendingFile = ref<any>(null);
const uploadDesc = ref("");

async function loadAusr() {
  try {
    const r = await http.get<any>("/api/AUSR", { params: { pageSize: 9999 } });
    if (r.code === 200) {
      const m: Record<string,string> = {};
      (r.data.items||[]).forEach((u:any) => m[u.account] = u.accountName || u.account);
      ausrMap.value = m;
    }
  } catch { /* ignore */ }
}

function loadAttachments() {
  if (!props.objectId) return;
  const params: any = { athClass: props.athClass, objectId: props.objectId };
  if (props.objectVersion) params.objectVersion = props.objectVersion;
  http.get<any>("/api/PDMATH", { params })
    .then(r => { if (r.code === 200) attachments.value = r.data.items || []; })
    .catch(() => {});
}

function beforeUpload(file: any) {
  const max = 50;
  if (file.size / 1024 / 1024 > max) {
    ElMessage.error(`文件不能超过${max}MB`);
    return false;
  }
  return true;
}

function onFileSelect(uploadFile: any) {
  pendingFile.value = uploadFile.raw;
  uploadDesc.value = uploadFile.name;
  showUploadDialog.value = true;
}

async function doUpload() {
  if (!pendingFile.value) return;
  uploading.value = true;
  try {
    const fd = new FormData();
    fd.append("file", pendingFile.value);
    fd.append("athDesc", uploadDesc.value);
    const verParam = props.objectVersion ? `&objectVersion=${encodeURIComponent(props.objectVersion)}` : "";
    const r = await http.request<any>("post", `/api/PDMATH/upload?athClass=${props.athClass}&objectId=${props.objectId}${verParam}`, {
      data: fd,
      headers: { "Content-Type": "multipart/form-data" }
    });
    if (r.code === 200) {
      ElMessage.success("上传成功");
      showUploadDialog.value = false;
      loadAttachments();
    } else {
      ElMessage.error(r.message || "上传失败");
    }
  } catch (e: any) {
    ElMessage.error(e?.message || "上传失败");
  } finally {
    uploading.value = false;
  }
}

function getDownloadUrl(id: number) {
  const token = getToken()?.accessToken || "";
  return `/api/PDMATH/${id}/download?token=${encodeURIComponent(token)}`;
}

function handlePreview(row: any) {
  window.open(getDownloadUrl(row.id));
}

function handleDownload(row: any) {
  const a = document.createElement("a");
  a.href = getDownloadUrl(row.id);
  a.download = row.fileName || "file";
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
}

async function handleDelete(row: any) {
  const r = await http.request<any>("delete", `/api/PDMATH/${row.id}`);
  if (r.code === 200) {
    ElMessage.success("删除成功");
    loadAttachments();
  } else {
    ElMessage.error(r.message || "删除失败");
  }
}

watch(() => props.objectId, (val) => { if (val) loadAttachments(); });
onMounted(() => { loadAusr(); if (props.objectId) loadAttachments(); });

defineExpose({ loadAttachments });
</script>

<style scoped>
.mb-4 { margin-bottom: 16px; }
.flex { display: flex; }
.justify-between { justify-content: space-between; }
.items-center { align-items: center; }
.text-base { font-size: 16px; }
.font-medium { font-weight: 500; }
</style>
