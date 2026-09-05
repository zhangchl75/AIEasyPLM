-- ASYS 系统参数表 ACLN 列配置
-- 如已有数据先清空再重新导入
DELETE FROM ACLN WHERE tablename = 'ASYS';

INSERT INTO ACLN (ID, tablename, columnname, chname, displayindex, isvisable, isfix, isreadonly, colwidth, RuleDisplay, IsNeed, IsNotNull, IsKey, DefaultValue)
VALUES
('ASYS ID',         'ASYS', 'ID',        'ID',        1,  1, 0, 1, 80,  0, 0, 0, 1, NULL),
('ASYS GroupName',  'ASYS', 'GroupName', '参数分组',   2,  1, 0, 0, 120, 0, 0, 1, 0, NULL),
('ASYS SortNo',     'ASYS', 'SortNo',    '排序号',     3,  1, 0, 0, 80,  0, 0, 0, 0, NULL),
('ASYS CateCode',   'ASYS', 'CateCode',  '类别代码',   4,  1, 0, 0, 120, 0, 0, 0, 0, NULL),
('ASYS FKey',       'ASYS', 'FKey',      '参数键',     5,  1, 0, 0, 130, 0, 0, 1, 0, NULL),
('ASYS FKeyName',   'ASYS', 'FKeyName',  '参数名称',   6,  1, 0, 0, 150, 0, 0, 0, 0, NULL),
('ASYS FValue',     'ASYS', 'FValue',    '参数值',     7,  1, 0, 0, 180, 0, 0, 0, 0, NULL),
('ASYS fDesc',      'ASYS', 'fDesc',     '描述',       8,  1, 0, 0, 150, 0, 0, 0, 0, NULL),
('ASYS isRead',     'ASYS', 'isRead',    '只读',       9,  1, 0, 0, 70,  0, 0, 0, 0, NULL),
('ASYS IsCheck',    'ASYS', 'IsCheck',   '需审核',     10, 1, 0, 0, 70,  0, 0, 0, 0, NULL),
('ASYS IsVisible',  'ASYS', 'IsVisible', '可见',       11, 1, 0, 0, 70,  0, 0, 0, 0, NULL),
('ASYS LinesNo',    'ASYS', 'LinesNo',   '行号',       12, 0, 0, 0, 80,  0, 0, 0, 0, NULL);
