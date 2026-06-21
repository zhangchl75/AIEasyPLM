-- pdptdviewforpddfl 视图 ACLN 配置
-- PDPTD + PDDFL + PDDVE + PDMAT + PDMVE 关联视图
-- ID = 表名 + 空格 + 列名

INSERT INTO ACLN (ID, tableName, columnname, chname, isvisable, isreadonly, IsNotNull, IsNeed, displayindex, colwidth, defaultValue) VALUES
-- PDPTD 列
('pdptdviewforpddfl Id',             'pdptdviewforpddfl', 'Id',             'ID',                0, 1, 0, 1, 0,  80,  NULL),
('pdptdviewforpddfl PDMVEId',        'pdptdviewforpddfl', 'PDMVEId',        '产品版本ID',        0, 0, 0, 0, 1,  100, NULL),
('pdptdviewforpddfl PDDVEId',        'pdptdviewforpddfl', 'PDDVEId',        '文档版本ID',        0, 0, 0, 0, 2,  100, NULL),
('pdptdviewforpddfl PDMATId',        'pdptdviewforpddfl', 'PDMATId',        '零部件ID',          0, 0, 0, 0, 3,  100, NULL),
('pdptdviewforpddfl PDMATVersion',   'pdptdviewforpddfl', 'PDMATVersion',   '零部件版本',        0, 0, 0, 0, 4,  100, NULL),
('pdptdviewforpddfl PDDFLId',        'pdptdviewforpddfl', 'PDDFLId',        '文档ID',            0, 0, 0, 0, 5,  100, NULL),
('pdptdviewforpddfl PDDFLVersion',   'pdptdviewforpddfl', 'PDDFLVersion',   '文档版本',          1, 0, 0, 0, 6,  100, NULL),
('pdptdviewforpddfl PartDocType',    'pdptdviewforpddfl', 'PartDocType',    '关联类型',          1, 0, 0, 0, 7,  120, NULL),
('pdptdviewforpddfl DocName',        'pdptdviewforpddfl', 'DocName',        '文档名称',          1, 0, 0, 0, 8,  200, NULL),
('pdptdviewforpddfl Remark',         'pdptdviewforpddfl', 'Remark',         '备注',              1, 0, 0, 0, 9,  150, NULL),
-- PDDFL 列
('pdptdviewforpddfl FileNo',         'pdptdviewforpddfl', 'FileNo',         '文件编号',          1, 0, 0, 0, 10, 120, NULL),
('pdptdviewforpddfl FileName',       'pdptdviewforpddfl', 'FileName',       '文件名称',          1, 0, 0, 0, 11, 200, NULL),
('pdptdviewforpddfl LastVersionf',   'pdptdviewforpddfl', 'LastVersionf',   '文档最新版本',      1, 0, 0, 0, 12, 100, NULL),
('pdptdviewforpddfl FileClassCode',  'pdptdviewforpddfl', 'FileClassCode',  '文件分类编码',      1, 0, 0, 0, 13, 120, NULL),
('pdptdviewforpddfl Owerf',          'pdptdviewforpddfl', 'Owerf',          '文档所有人',        1, 0, 0, 0, 14, 100, NULL),
('pdptdviewforpddfl CheckoutStatusf','pdptdviewforpddfl', 'CheckoutStatusf','文档检出状态',      1, 0, 0, 0, 15, 100, NULL),
-- PDDVE 列
('pdptdviewforpddfl Statef',         'pdptdviewforpddfl', 'Statef',         '文档状态',          1, 0, 0, 0, 16, 100, NULL),
('pdptdviewforpddfl ThumbnailIdf',   'pdptdviewforpddfl', 'ThumbnailIdf',   '文档缩略图',        0, 0, 0, 0, 17, 100, NULL),
-- PDMAT 列
('pdptdviewforpddfl ICode',          'pdptdviewforpddfl', 'ICode',          '物料编码',          1, 0, 0, 0, 18, 120, NULL),
('pdptdviewforpddfl IName',          'pdptdviewforpddfl', 'IName',          '物料名称',          1, 0, 0, 0, 19, 200, NULL),
('pdptdviewforpddfl IType',          'pdptdviewforpddfl', 'IType',          '物料分类',          1, 0, 0, 0, 20, 120, NULL),
('pdptdviewforpddfl Owner',          'pdptdviewforpddfl', 'Owner',          '零部件所有人',      1, 0, 0, 0, 21, 100, NULL),
('pdptdviewforpddfl LastVersion',    'pdptdviewforpddfl', 'LastVersion',    '零部件最新版本',    1, 0, 0, 0, 22, 100, NULL),
('pdptdviewforpddfl CheckoutStatus', 'pdptdviewforpddfl', 'CheckoutStatus', '零部件检出状态',    1, 0, 0, 0, 23, 100, NULL),
-- PDMVE 列
('pdptdviewforpddfl State',          'pdptdviewforpddfl', 'State',          '零部件状态',        1, 0, 0, 0, 24, 100, NULL),
('pdptdviewforpddfl ThumbnailId',    'pdptdviewforpddfl', 'ThumbnailId',    '零部件缩略图',      0, 0, 0, 0, 25, 100, NULL);
