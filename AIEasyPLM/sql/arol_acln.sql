-- 角色管理 AROL ACLN 列配置（手动执行）

INSERT INTO `ACLN` (`ID`, `tablename`, `columnname`, `chname`, `isvisable`, `displayindex`, `colwidth`, `isfix`, `isreadonly`, `RuleNo`, `RuleDisplay`, `ResultDisplay`, `IsNeed`, `IsNotNull`, `IsKey`, `IsHead`, `IsSum`, `IsChange`) VALUES
('AROL RoleCode',  'AROL', 'RoleCode',  '角色编码', 1, 1, 140, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0),
('AROL RoleName',  'AROL', 'RoleName',  '角色名称', 1, 2, 150, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0),
('AROL RoleDesc',  'AROL', 'RoleDesc',  '角色描述', 1, 3, 200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AROL RoleGroup', 'AROL', 'RoleGroup', '角色分组', 1, 4, 120, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AROL State',     'AROL', 'State',     '状态',     1, 5,  80, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0),
('AROL RType',     'AROL', 'RType',     '角色类型', 1, 6, 100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AROL Creator',   'AROL', 'Creator',   '创建人',   1, 7, 100, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AROL CreateDate','AROL', 'CreateDate','创建时间', 1, 8, 140, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AROL Remark',    'AROL', 'Remark',    '备注',     1, 9, 200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
