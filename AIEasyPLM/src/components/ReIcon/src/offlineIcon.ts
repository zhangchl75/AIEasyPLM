// 这里存放本地图标，在 src/layout/index.vue 文件中加载，避免在首启动加载
import { getSvgInfo } from "@pureadmin/utils";
import { addIcon } from "@iconify/vue/dist/offline";

// https://icon-sets.iconify.design/ep/?keyword=ep
import EpHomeFilled from "~icons/ep/home-filled?raw";
import EpTimer from "~icons/ep/timer?raw";
import EpGoods from "~icons/ep/goods?raw";
import EpNotebook from "~icons/ep/notebook?raw";
import EpCollection from "~icons/ep/collection?raw";
import EpSetting from "~icons/ep/setting?raw";
import EpEdit from "~icons/ep/edit?raw";

// https://icon-sets.iconify.design/ri/?keyword=ri
import RiSearchLine from "~icons/ri/search-line?raw";
import RiInformationLine from "~icons/ri/information-line?raw";

const icons = [
  // Element Plus Icon
  ["ep/home-filled", EpHomeFilled],
  ["ep/timer", EpTimer],
  ["ep/goods", EpGoods],
  ["ep/notebook", EpNotebook],
  ["ep/collection", EpCollection],
  ["ep/setting", EpSetting],
  ["ep/edit", EpEdit],
  // Remix Icon
  ["ri/search-line", RiSearchLine],
  ["ri/information-line", RiInformationLine]
];

// 本地菜单图标，后端在路由的 icon 中返回对应的图标字符串并且前端在此处使用 addIcon 添加即可渲染菜单图标
icons.forEach(([name, icon]) => {
  addIcon(name as string, getSvgInfo(icon as string));
});
