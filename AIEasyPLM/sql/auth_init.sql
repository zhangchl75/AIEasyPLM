-- ============================================================
-- AUTH 权限表初始化：二级菜单 × 权限类型 笛卡尔积
-- 执行前请确认 ADIC 表中 DICCLASS='权限类型' 的记录已存在
-- 如已存在部分记录，脚本中 ON DUPLICATE KEY 会跳过不更新
-- ============================================================

REPLACE INTO `auth` (`AuthCode`, `AuthName`, `MenuName`, `AuthType`, `State`, `Remark`)
SELECT
  CONCAT(m.MenuName, '_', t.DicCode) AS AuthCode,
  CONCAT(m.MenuTitle, '_', t.DicName) AS AuthName,
  m.MenuName,
  t.DicCode,
  1,
  NULL
FROM (
  SELECT 'Welcome' AS MenuName, '首页' AS MenuTitle
  UNION ALL SELECT 'TaskList', '任务列表'
  UNION ALL SELECT 'MyWorkSpace', '工作区'
  UNION ALL SELECT 'ProductLibrary', '产品库'
  UNION ALL SELECT 'ProductSelfMade', '自制件库'
  UNION ALL SELECT 'ProductStandard', '标准件库'
  UNION ALL SELECT 'ProductGeneral', '通用件库'
  UNION ALL SELECT 'ProductEnterprise', '企标件库'
  UNION ALL SELECT 'ProductStorage', '存储库'
  UNION ALL SELECT 'ProductFlow', '流程单'
  UNION ALL SELECT 'ProductRelease', '发放单'
  UNION ALL SELECT 'ProjectList', '项目列表'
  UNION ALL SELECT 'ProjectTaskStats', '任务统计'
  UNION ALL SELECT 'DataDict', '数据字典'
  UNION ALL SELECT 'DataDept', '部门管理'
  UNION ALL SELECT 'DataEmployee', '员工管理'
  UNION ALL SELECT 'DataDocType', '文档类型'
  UNION ALL SELECT 'DataDocCategory', '文档分类'
  UNION ALL SELECT 'DataFileAttr', '文件属性'
  UNION ALL SELECT 'UserManagement', '用户管理'
  UNION ALL SELECT 'FormSetting', '表单设置'
  UNION ALL SELECT 'RoleManagement', '角色管理'
  UNION ALL SELECT 'PermissionSetting', '权限设置'
  UNION ALL SELECT 'FlowTemplate', '流程模板'
  UNION ALL SELECT 'SysParam', '系统参数'
  UNION ALL SELECT 'AuditLog', '操作日志'
  UNION ALL SELECT 'ChangePwd', '修改密码'
) m
CROSS JOIN (
  SELECT DicCode, DicName FROM ADIC WHERE DicClass = '权限类型' AND IsUse = 1
) t;
