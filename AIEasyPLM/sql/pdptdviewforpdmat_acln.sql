-- pdptdviewforpdmat 视图 ACLN 配置
-- PDPTD + PDMAT + PDMVE + PDDFL + PDDVE 关联视图
-- ID = 表名 + 空格 + 列名

INSERT INTO ACLN (ID, tableName, columnname, chname, isvisable, isreadonly, IsNotNull, IsNeed, displayindex, colwidth, defaultValue) VALUES
-- PDPTD 列
('pdptdviewforpdmat Id',             'pdptdviewforpdmat', 'Id',             'ID',                0, 1, 0, 1, 0,  80,  NULL),
('pdptdviewforpdmat PDMVEId',        'pdptdviewforpdmat', 'PDMVEId',        '产品版本ID',        0, 0, 0, 0, 1,  100, NULL),
('pdptdviewforpdmat PDDVEId',        'pdptdviewforpdmat', 'PDDVEId',        '文档版本ID',        0, 0, 0, 0, 2,  100, NULL),
('pdptdviewforpdmat PDMATId',        'pdptdviewforpdmat', 'PDMATId',        '零部件ID',          0, 0, 0, 0, 3,  100, NULL),
('pdptdviewforpdmat PDMATVersion',   'pdptdviewforpdmat', 'PDMATVersion',   '零部件版本',        1, 0, 0, 0, 4,  100, NULL),
('pdptdviewforpdmat PDDFLId',        'pdptdviewforpdmat', 'PDDFLId',        '文档ID',            0, 0, 0, 0, 5,  100, NULL),
('pdptdviewforpdmat PDDFLVersion',   'pdptdviewforpdmat', 'PDDFLVersion',   '文档版本',          1, 0, 0, 0, 6,  100, NULL),
('pdptdviewforpdmat PartDocType',    'pdptdviewforpdmat', 'PartDocType',    '关联类型',          1, 0, 0, 0, 7,  120, NULL),
('pdptdviewforpdmat DocName',        'pdptdviewforpdmat', 'DocName',        '文档名称',          1, 0, 0, 0, 8,  200, NULL),
('pdptdviewforpdmat Remark',         'pdptdviewforpdmat', 'Remark',         '备注',              1, 0, 0, 0, 9,  150, NULL),
-- PDMAT 列
('pdptdviewforpdmat ICode',          'pdptdviewforpdmat', 'ICode',          '物料编码',          1, 0, 0, 0, 10, 120, NULL),
('pdptdviewforpdmat IName',          'pdptdviewforpdmat', 'IName',          '物料名称',          1, 0, 0, 0, 11, 200, NULL),
('pdptdviewforpdmat IType',          'pdptdviewforpdmat', 'IType',          '物料分类',          1, 0, 0, 0, 12, 120, NULL),
('pdptdviewforpdmat Owner',          'pdptdviewforpdmat', 'Owner',          '零部件所有人',      1, 0, 0, 0, 13, 100, NULL),
('pdptdviewforpdmat LastVersion',    'pdptdviewforpdmat', 'LastVersion',    '零部件最新版本',    1, 0, 0, 0, 14, 100, NULL),
('pdptdviewforpdmat CheckoutStatus', 'pdptdviewforpdmat', 'CheckoutStatus', '零部件检出状态',    1, 0, 0, 0, 15, 100, NULL),
-- PDMVE 列
('pdptdviewforpdmat State',          'pdptdviewforpdmat', 'State',          '零部件状态',        1, 0, 0, 0, 16, 100, NULL),
('pdptdviewforpdmat ThumbnailId',    'pdptdviewforpdmat', 'ThumbnailId',    '零部件缩略图',      0, 0, 0, 0, 17, 100, NULL),
-- PDDFL 列
('pdptdviewforpdmat FileNo',         'pdptdviewforpdmat', 'FileNo',         '文件编号',          1, 0, 0, 0, 18, 120, NULL),
('pdptdviewforpdmat FileName',       'pdptdviewforpdmat', 'FileName',       '文件名称',          1, 0, 0, 0, 19, 200, NULL),
('pdptdviewforpdmat LastVersionf',   'pdptdviewforpdmat', 'LastVersionf',   '文档最新版本',      1, 0, 0, 0, 20, 100, NULL),
('pdptdviewforpdmat FileClassCode',  'pdptdviewforpdmat', 'FileClassCode',  '文件分类编码',      1, 0, 0, 0, 21, 120, NULL),
('pdptdviewforpdmat Owerf',          'pdptdviewforpdmat', 'Owerf',          '文档所有人',        1, 0, 0, 0, 22, 100, NULL),
('pdptdviewforpdmat CheckoutStatusf','pdptdviewforpdmat', 'CheckoutStatusf','文档检出状态',      1, 0, 0, 0, 23, 100, NULL),
-- PDDVE 列
('pdptdviewforpdmat Statef',         'pdptdviewforpdmat', 'Statef',         '文档状态',          1, 0, 0, 0, 24, 100, NULL),
('pdptdviewforpdmat ThumbnailIdf',   'pdptdviewforpdmat', 'ThumbnailIdf',   '文档缩略图',        0, 0, 0, 0, 25, 100, NULL);
