/**
 * .NET 兼容的 camelCase 键名转换。
 *
 * .NET 的 JsonNamingPolicy.CamelCase 规则：
 * - 全大写缩写（如 GW、NW、ID） → 全小写（gw、nw、id）
 * - 连续大写前缀（如 PDMAT、PDDFL） → 整体小写（pdmat、pddfl）
 * - 标准 PascalCase（如 GetType、UnitCode） → 仅首字母小写（getType、unitCode）
 *
 * 前端 ACLN 列名、toCamelKeys 等所有键名转换都应使用此函数，确保一致性。
 */
export function camelName(name: string): string {
  if (!name) return "";
  // 全大写缩写 → 全小写（匹配 .NET 行为）
  if (name === name.toUpperCase()) return name.toLowerCase();
  // 匹配 .NET 8 CamelCase：找到连续大写前缀的边界
  let i = 0;
  while (i < name.length && name[i] === name[i].toUpperCase() && name[i] !== name[i].toLowerCase()) {
    i++;
  }
  // 如果前缀超过1个字符且后面跟着小写字母，回退一位（最后一个大写属于下一个词）
  if (i > 1 && i < name.length) i--;
  // 前缀整体小写 + 剩余部分保持原样
  return name.substring(0, i).toLowerCase() + name.substring(i);
}

/**
 * 将对象的所有键名转换为 .NET 兼容的 camelCase。
 */
export function toCamelKeys(obj: any): any {
  if (!obj) return {};
  const r: any = {};
  for (const k of Object.keys(obj)) r[camelName(k)] = obj[k];
  return r;
}
