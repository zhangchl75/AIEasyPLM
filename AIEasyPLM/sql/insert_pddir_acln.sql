-- PDDIR 表 ACLN 列配置
-- 参照已有表的字段命名规则生成

INSERT INTO [AIPLM].[ACLN] ([ID],[tablename],[columnname],[chname],[enname],[displayindex],[isvisable],[isfix],[isreadonly],[colwidth],[RuleNo],[RuleDisplay],[ResultDisplay],[IsNeed],[IsNotNull],[IsKey],[IsHead],[IsSum],[IsChange],[FilterFieldShow],[QueryFieldShow],[DataWindowFieldShow],[DefaultSort],[SortNo])
VALUES
('PDDIR Id',          'PDDIR','Id',          'ID',      'Id',          0, 1,0,0, 80,  0,1,1,0,0,1,1,0,0,0,0,0,NULL,0),
('PDDIR DirCode',     'PDDIR','DirCode',     '目录编码','Dir Code',    1, 1,0,0, 120, 1,1,1,0,0,0,1,0,0,0,0,0,NULL,1),
('PDDIR DirName',     'PDDIR','DirName',     '目录名称','Dir Name',    2, 1,0,0, 160, 2,1,1,1,1,0,1,0,0,1,1,0,NULL,2),
('PDDIR Description', 'PDDIR','Description', '描述',    'Description', 3, 1,0,0, 180, 3,1,1,0,0,0,1,0,0,0,0,0,NULL,3),
('PDDIR PId',         'PDDIR','PId',         '父级ID',  'Parent Id',   4, 1,0,0, 80,  4,1,1,0,0,0,1,0,0,0,0,0,NULL,4),
('PDDIR FolderType',  'PDDIR','FolderType',  '文件夹类型','Folder Type',5, 1,0,0, 120, 5,1,1,0,0,0,1,0,0,0,0,0,NULL,5),
('PDDIR CreateDate',  'PDDIR','CreateDate',  '创建时间','Create Date', 6, 1,0,0, 140, 6,1,1,0,0,0,1,0,0,0,0,0,NULL,6),
('PDDIR Creator',     'PDDIR','Creator',     '创建人',  'Creator',     7, 1,0,0, 100, 7,1,1,0,0,0,1,0,0,0,0,0,NULL,7),
('PDDIR UpdateDate',  'PDDIR','UpdateDate',  '更新时间','Update Date', 8, 0,0,0, 140, 8,1,1,0,0,0,1,0,0,0,0,0,NULL,8),
('PDDIR Updator',     'PDDIR','Updator',     '更新人',  'Updator',     9, 0,0,0, 100, 9,1,1,0,0,0,1,0,0,0,0,0,NULL,9),
('PDDIR Owner',       'PDDIR','Owner',       '负责人',  'Owner',       10,0,0,0, 100,10,1,1,0,0,0,1,0,0,0,0,0,NULL,10),
('PDDIR IsSystem',    'PDDIR','IsSystem',    '系统',    'Is System',   11,0,0,0, 70,  0,0,1,0,0,0,1,0,0,0,0,0,NULL,11),
('PDDIR Remark',      'PDDIR','Remark',      '备注',    'Remark',      12,0,0,0, 160, 0,0,1,0,0,0,1,0,0,0,0,0,NULL,12);
