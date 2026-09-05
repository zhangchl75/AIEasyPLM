-- 流程模板 ACLN 列配置（表已由用户创建，此处仅补充列配置数据）
-- AFLOW 实际列: Id, FlowName, FlowCode, FlowDesc, FlowClass, FlowForm, TempleteState, IsTemplete, IsPublic, IsHaveObject, FlowState, ObjectClass, ObjectId, Creator, CreateDate, Updator, UpdateDate, Remark

-- ACLN: AFLOW（列表可见列 + 编辑表单字段）
INSERT INTO `ACLN` (`ID`, `tablename`, `columnname`, `chname`, `isvisable`, `displayindex`, `colwidth`, `isfix`, `isreadonly`, `RuleNo`, `RuleDisplay`, `ResultDisplay`, `IsNeed`, `IsNotNull`, `IsKey`, `IsHead`, `IsSum`, `IsChange`) VALUES
('AFLOW FlowName',   'AFLOW', 'FlowName',   '流程名称',   1, 1,  160, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0),
('AFLOW FlowCode',   'AFLOW', 'FlowCode',   '流程编码',   1, 2,  140, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW FlowClass',  'AFLOW', 'FlowClass',  '流程分类',   1, 3,  120, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW FlowForm',   'AFLOW', 'FlowForm',   '单据类型',   1, 4,  120, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW TempleteState','AFLOW','TempleteState','模板状态', 1, 5,  100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW IsPublic',   'AFLOW', 'IsPublic',   '是否发布',   1, 6,   90, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW FlowDesc',   'AFLOW', 'FlowDesc',   '流程描述',   1, 7,  200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW Creator',    'AFLOW', 'Creator',    '创建人',     1, 8,  100, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW CreateDate', 'AFLOW', 'CreateDate', '创建时间',   1, 9,  140, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW Updator',    'AFLOW', 'Updator',    '更新人',     0, 10, 100, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW UpdateDate', 'AFLOW', 'UpdateDate', '更新时间',   0, 11, 140, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW Remark',     'AFLOW', 'Remark',     '备注',       0, 12, 200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW IsHaveObject','AFLOW','IsHaveObject','关联对象',  0, 13,  90, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW FlowState',  'AFLOW', 'FlowState',  '流程状态',   0, 14, 100, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW ObjectClass','AFLOW', 'ObjectClass','对象类型',   0, 15, 120, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW ObjectId',   'AFLOW', 'ObjectId',   '对象ID',     0, 16, 120, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOW IsTemplete', 'AFLOW', 'IsTemplete', '是否模板',   0, 17,  90, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0);

-- ACLN: AFLOWN（设计器节点属性字段）
INSERT INTO `ACLN` (`ID`, `tablename`, `columnname`, `chname`, `isvisable`, `displayindex`, `colwidth`, `isfix`, `isreadonly`, `RuleNo`, `RuleDisplay`, `ResultDisplay`, `IsNeed`, `IsNotNull`, `IsKey`, `IsHead`, `IsSum`, `IsChange`) VALUES
('AFLOWN FNodeNo',    'AFLOWN', 'FNodeNo',    '节点序号',     1, 1,  80,  0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0),
('AFLOWN FNodeName',  'AFLOWN', 'FNodeName',  '节点名称',     1, 2,  200, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0),
('AFLOWN Checker',    'AFLOWN', 'Checker',    '审核人',       1, 3,  180, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN CheckRole',  'AFLOWN', 'CheckRole',  '审核角色',     1, 4,  180, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN FNodeEvent', 'AFLOWN', 'FNodeEvent', '节点事件',     1, 5,  180, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN FNodeState', 'AFLOWN', 'FNodeState', '节点状态',     0, 0,  100, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN IsCanSelect','AFLOWN', 'IsCanSelect','是否可选',     1, 7,  100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN HaveTask',   'AFLOWN', 'HaveTask',   '是否有任务',   1, 8,  100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN FNodeTask',  'AFLOWN', 'FNodeTask',  '任务ID',       1, 9,  220, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN Remark',     'AFLOWN', 'Remark',     '备注',         1, 10, 300, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN RealyChecker','AFLOWN','RealyChecker','实际审核人',  0, 11, 120, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN CheckerResult','AFLOWN','CheckerResult','审核结果',  0, 12, 100, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN CheckerDesc','AFLOWN', 'CheckerDesc','审核意见',     0, 13, 200, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0),
('AFLOWN CheckDate',  'AFLOWN', 'CheckDate',  '审核时间',     0, 14, 140, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0);
