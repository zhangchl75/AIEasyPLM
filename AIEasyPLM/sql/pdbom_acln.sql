-- PDBOM 表 ACLN 配置
-- ID = 表名 + 空格 + 列名
INSERT INTO ACLN (ID, tableName, columnname, chname, isvisable, isreadonly, IsNotNull, IsNeed, displayindex, colwidth, defaultValue) VALUES
('PDBOM Id',             'PDBOM', 'Id',            'ID',        0, 1, 0, 1, 0,  80,  NULL),
('PDBOM LinesNo',        'PDBOM', 'LinesNo',       '行号',      1, 0, 0, 0, 1,  80,  NULL),
('PDBOM ObjectClass',    'PDBOM', 'ObjectClass',   '对象类型',  1, 0, 1, 1, 2,  100, NULL),
('PDBOM ObjectId',       'PDBOM', 'ObjectId',      '对象ID',    0, 1, 1, 1, 3,  100, NULL),
('PDBOM ObjectVersion',  'PDBOM', 'ObjectVersion', '版本',      1, 0, 0, 0, 4,  100, NULL),
('PDBOM Quantity',       'PDBOM', 'Quantity',      '数量',      1, 0, 0, 0, 5,  80,  NULL),
('PDBOM UnitCode',       'PDBOM', 'UnitCode',      '单位',      1, 0, 0, 0, 7,  80,  NULL),
('PDBOM Remark',         'PDBOM', 'Remark',        '备注',      1, 0, 0, 0, 8,  150, NULL),
('PDBOM Creator',        'PDBOM', 'Creator',       '创建人',    1, 1, 0, 0, 9,  100, NULL),
('PDBOM CreateDate',     'PDBOM', 'CreateDate',    '创建日期',  1, 1, 0, 0, 10, 120, NULL),
('PDBOM Updator',        'PDBOM', 'Updator',       '更新人',    0, 1, 0, 0, 11, 100, NULL),
('PDBOM UpdateDate',     'PDBOM', 'UpdateDate',    '更新日期',  0, 1, 0, 0, 12, 120, NULL),
('PDBOM PId',            'PDBOM', 'PId',           '父节点ID',  0, 1, 0, 0, 13, 100, NULL),
('PDBOM C1',             'PDBOM', 'C1',            'C1',        0, 0, 0, 0, 14, 100, NULL),
('PDBOM C2',             'PDBOM', 'C2',            'C2',        0, 0, 0, 0, 15, 100, NULL),
('PDBOM C3',             'PDBOM', 'C3',            'C3',        0, 0, 0, 0, 16, 100, NULL),
('PDBOM C4',             'PDBOM', 'C4',            'C4',        0, 0, 0, 0, 17, 100, NULL),
('PDBOM C5',             'PDBOM', 'C5',            'C5',        0, 0, 0, 0, 18, 100, NULL);
