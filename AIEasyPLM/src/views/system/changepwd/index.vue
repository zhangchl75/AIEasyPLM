<template>
  <div class="p-4">
    <el-row :gutter="24">
      <el-col :span="12">
        <el-card shadow="never">
          <template #header><div class="text-lg font-medium">修改密码</div></template>
          <el-form ref="pwdRef" :model="pwdForm" :rules="pwdRules" label-width="100px" style="max-width:400px">
            <el-form-item label="原密码" prop="oldPwd"><el-input v-model="pwdForm.oldPwd" type="password" show-password /></el-form-item>
            <el-form-item label="新密码" prop="newPwd"><el-input v-model="pwdForm.newPwd" type="password" show-password /></el-form-item>
            <el-form-item label="确认密码" prop="confirmPwd"><el-input v-model="pwdForm.confirmPwd" type="password" show-password /></el-form-item>
            <el-form-item><el-button type="primary" :loading="pwdLoading" @click="handleChangePwd">修改密码</el-button></el-form-item>
          </el-form>
        </el-card>
      </el-col>
      <el-col :span="12">
        <el-card shadow="never">
          <template #header><div class="text-lg font-medium">电子签名</div></template>
          <div style="border:1px solid #dcdfe6;border-radius:4px;background:#fff">
            <canvas ref="signCanvas" width="400" height="200" style="width:100%;cursor:crosshair"
              @mousedown="startSign" @mousemove="moveSign" @mouseup="endSign" @mouseleave="endSign"
              @touchstart.prevent="startSignTouch" @touchmove.prevent="moveSignTouch" @touchend="endSign"></canvas>
          </div>
          <div class="flex gap-2 mt-3">
            <el-button @click="clearSign">清除</el-button>
            <el-button type="primary" :loading="signLoading" @click="handleSaveSign">保存签名</el-button>
          </div>
        </el-card>
      </el-col>
    </el-row>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ChangePwd" });
import { ref, reactive, onMounted } from "vue";
import { ElMessage, type FormInstance } from "element-plus";
import { http } from "@/utils/http";

// Password
const pwdRef = ref<FormInstance>();
const pwdLoading = ref(false);
const pwdForm = reactive({ oldPwd: "", newPwd: "", confirmPwd: "" });
const pwdRules = {
  oldPwd: [{ required: true, message: "请输入原密码" }],
  newPwd: [{ required: true, min: 6, message: "至少6位" }],
  confirmPwd: [{ required: true, validator: (_r: any, v: string, cb: any) => cb(v !== pwdForm.newPwd ? new Error("两次密码不一致") : undefined) }]
};

async function handleChangePwd() {
  const ok = await pwdRef.value?.validate().catch(() => false);
  if (!ok) return; pwdLoading.value = true;
  try {
    const r = await http.request<any>("post", "/api/Auth/change-pwd", { data: { oldPwd: pwdForm.oldPwd, newPwd: pwdForm.newPwd } });
    if (r.code === 200) { ElMessage.success("密码修改成功"); pwdForm.oldPwd = ""; pwdForm.newPwd = ""; pwdForm.confirmPwd = ""; }
    else ElMessage.error(r.message);
  } finally { pwdLoading.value = false; }
}

// Signature Canvas
const signCanvas = ref<HTMLCanvasElement>();
const signLoading = ref(false);
let drawing = false;
let ctx: CanvasRenderingContext2D | null = null;

onMounted(() => { ctx = signCanvas.value?.getContext("2d") || null; if (ctx) { ctx.strokeStyle = "#000"; ctx.lineWidth = 2; } });

function getPos(e: MouseEvent | Touch) {
  const c = signCanvas.value!;
  const rect = c.getBoundingClientRect();
  const scaleX = c.width / rect.width;
  const scaleY = c.height / rect.height;
  return { x: (e.clientX - rect.left) * scaleX, y: (e.clientY - rect.top) * scaleY };
}
function startSign(e: MouseEvent) { drawing = true; const p = getPos(e); ctx?.beginPath(); ctx?.moveTo(p.x, p.y); }
function moveSign(e: MouseEvent) { if (!drawing) return; const p = getPos(e); ctx?.lineTo(p.x, p.y); ctx?.stroke(); }
function endSign() { drawing = false; }
function startSignTouch(e: TouchEvent) { const t = e.touches[0]; if (t) { drawing = true; const p = getPos(t); ctx?.beginPath(); ctx?.moveTo(p.x, p.y); } }
function moveSignTouch(e: TouchEvent) { if (!drawing) return; const t = e.touches[0]; if (t) { const p = getPos(t); ctx?.lineTo(p.x, p.y); ctx?.stroke(); } }
function clearSign() { ctx?.clearRect(0, 0, 400, 200); }

async function handleSaveSign() {
  const dataUrl = signCanvas.value?.toDataURL("image/png");
  if (!dataUrl || dataUrl === "data:,") { ElMessage.warning("请先签名"); return; }
  const base64 = dataUrl.split(",")[1];
  signLoading.value = true;
  try {
    const r = await http.request<any>("post", "/api/Auth/save-sign", { data: { signPic: base64 } });
    if (r.code === 200) ElMessage.success("签名保存成功");
    else ElMessage.error(r.message);
  } finally { signLoading.value = false; }
}
</script>

<style scoped>
.p-4 { padding: 16px; }
.mt-3 { margin-top: 12px; }
.flex { display: flex; }
.gap-2 { gap: 8px; }
.text-lg { font-size: 18px; }
.font-medium { font-weight: 500; }
</style>
