<template>
  <div class="gantt-container" ref="containerRef">
    <div class="gantt-split">
      <div class="gantt-left" :style="{ width: leftWidth + 'px' }">
        <div class="gantt-header-row">
          <span class="gantt-col" style="width:60px">WBS</span>
          <span class="gantt-col" style="flex:1">任务名称</span>
          <span class="gantt-col" style="width:70px">工时</span>
        </div>
        <div class="gantt-body" ref="leftBody" @scroll="syncScroll">
          <div v-for="(t, i) in flatList" :key="t.id" class="gantt-row" :style="{ height: rowH + 'px', paddingLeft: (t._level * 16 + 8) + 'px' }">
            <span class="gantt-col" style="width:60px;font-size:12px">{{ t.wbs || '' }}</span>
            <span class="gantt-col" style="flex:1;font-size:12px" :title="t.taskName">{{ t.taskName || '' }}</span>
            <span class="gantt-col" style="width:70px;font-size:12px">{{ t.manHour || '' }}</span>
          </div>
        </div>
      </div>
      <div class="gantt-splitter" @mousedown="startResize" />
      <div class="gantt-right" ref="rightRef">
        <canvas ref="canvasRef" :width="canvasW" :height="canvasH" />
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted, nextTick } from "vue";
import type { TaskDto } from "@/api/proj";

const props = defineProps<{ tasks: TaskDto[] }>();

const rowH = 30; const headerH = 30;
const containerRef = ref<HTMLElement>();
const canvasRef = ref<HTMLCanvasElement>();
const leftBody = ref<HTMLElement>();
const rightRef = ref<HTMLElement>();
const leftWidth = ref(350);

// 将树形任务扁平化
interface FlatTask extends TaskDto { _level: number; }
const flatList = computed<FlatTask[]>(() => {
  const result: FlatTask[] = [];
  function walk(list: TaskDto[], level: number) {
    for (const t of list) {
      result.push({ ...t, _level: level });
      const children = props.tasks.filter(c => c.pId === t.id);
      if (children.length) walk(children, level + 1);
    }
  }
  const roots = props.tasks.filter(t => !t.pId || t.pId === 0);
  walk(roots, 0);
  return result;
});

const totalRows = computed(() => flatList.value.length);
const canvasW = computed(() => rightRef.value?.clientWidth || 800);
const canvasH = computed(() => Math.max(headerH + totalRows.value * rowH, 200));

// 日期范围
const dateRange = computed(() => {
  let min = Infinity, max = -Infinity;
  for (const t of flatList.value) {
    if (t.setStartDate) { const d = new Date(t.setStartDate).getTime(); if (d < min) min = d; if (d > max) max = d; }
    if (t.setCompleteDate) { const d = new Date(t.setCompleteDate).getTime(); if (d < min) min = d; if (d > max) max = d; }
  }
  if (min === Infinity) { min = Date.now(); max = Date.now() + 86400000 * 10; }
  return { min: new Date(min - 86400000), max: new Date(max + 86400000), days: Math.ceil((max - min) / 86400000) + 3 };
});

function draw() {
  const canvas = canvasRef.value; if (!canvas) return;
  const ctx = canvas.getContext("2d"); if (!ctx) return;
  const w = canvas.width, h = canvas.height;
  ctx.clearRect(0, 0, w, h);

  const { min, days } = dateRange.value;
  const barLeft = 60;
  const dayW = (w - barLeft) / days;

  // 日期标题
  ctx.font = "10px sans-serif";
  ctx.fillStyle = "#888";
  for (let d = 0; d < days; d++) {
    const day = new Date(min.getTime() + d * 86400000);
    const x = barLeft + d * dayW;
    if (d % 2 === 0 && x + dayW < w) {
      ctx.fillText(`${day.getMonth()+1}-${day.getDate()}`, x + 2, 14);
      ctx.strokeStyle = "#eee"; ctx.beginPath(); ctx.moveTo(x, headerH); ctx.lineTo(x, h); ctx.stroke();
    }
  }

  // 任务条
  for (let i = 0; i < flatList.value.length; i++) {
    const t = flatList.value[i];
    const y = headerH + i * rowH;
    if (!t.setStartDate || !t.setCompleteDate) continue;
    const st = new Date(t.setStartDate).getTime();
    const ed = new Date(t.setCompleteDate).getTime();
    const barX = barLeft + (st - min.getTime()) / 86400000 * dayW;
    const barW = Math.max(4, (ed - st) / 86400000 * dayW);

    const isParent = props.tasks.some(c => c.pId === t.id);
    ctx.fillStyle = isParent ? "rgba(100,149,237,0.7)" : "rgba(70,130,180,0.7)";
    ctx.fillRect(barX, y + 5, barW, rowH - 10);

    // 进度
    const pct = parseInt(t.processDesc || "0") || 0;
    if (pct > 0 && pct <= 100) {
      ctx.fillStyle = isParent ? "rgba(50,99,187,0.8)" : "rgba(40,80,130,0.8)";
      ctx.fillRect(barX, y + 5, barW * pct / 100, rowH - 10);
    }
    ctx.strokeStyle = "#1a3a5c"; ctx.strokeRect(barX, y + 5, barW, rowH - 10);
  }

  // 今日线
  const todayX = barLeft + (Date.now() - min.getTime()) / 86400000 * dayW;
  if (todayX > barLeft && todayX < w) {
    ctx.strokeStyle = "red"; ctx.beginPath(); ctx.moveTo(todayX, headerH); ctx.lineTo(todayX, h); ctx.stroke();
  }

  // 行分隔线
  ctx.strokeStyle = "#e0e0e0"; ctx.setLineDash([4, 4]);
  for (let i = 1; i <= flatList.value.length; i++) {
    ctx.beginPath(); ctx.moveTo(0, headerH + i * rowH); ctx.lineTo(w, headerH + i * rowH); ctx.stroke();
  }
  ctx.setLineDash([]);
}

watch(flatList, () => nextTick(draw), { deep: true });

function syncScroll(e: Event) { rightRef.value!.scrollTop = (e.target as HTMLElement).scrollTop; }

let resizing = false;
function startResize(e: MouseEvent) { resizing = true; document.addEventListener("mousemove", doResize); document.addEventListener("mouseup", stopResize); }
function doResize(e: MouseEvent) { if (resizing) leftWidth.value = Math.max(200, e.clientX - (containerRef.value?.getBoundingClientRect().left || 0)); }
function stopResize() { resizing = false; document.removeEventListener("mousemove", doResize); document.removeEventListener("mouseup", stopResize); }

onMounted(() => nextTick(draw));
</script>

<style scoped>
.gantt-container{width:100%;height:500px;border:1px solid #e4e7ed;border-radius:4px;overflow:hidden}
.gantt-split{display:flex;height:100%}
.gantt-left{min-width:200px;border-right:1px solid #e4e7ed;overflow:hidden;display:flex;flex-direction:column}
.gantt-header-row{display:flex;height:30px;line-height:30px;background:#f5f7fa;border-bottom:1px solid #e4e7ed;font-size:12px;font-weight:600;flex-shrink:0}
.gantt-col{padding:0 4px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.gantt-body{flex:1;overflow-y:auto;overflow-x:hidden}
.gantt-body::-webkit-scrollbar{width:6px}
.gantt-row{display:flex;align-items:center;border-bottom:1px solid #f0f0f0;cursor:default}
.gantt-row:hover{background:#f0f4ff}
.gantt-splitter{width:6px;cursor:col-resize;background:#e4e7ed;flex-shrink:0}
.gantt-splitter:hover{background:#c0c4cc}
.gantt-right{flex:1;overflow-y:auto;position:relative}
</style>
