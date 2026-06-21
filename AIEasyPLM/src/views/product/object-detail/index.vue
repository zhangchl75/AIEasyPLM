<template>
  <div class="detail-container">
    <div class="flex items-center gap-2 mb-4" style="justify-content:center">
      <span class="detail-title-tag">{{ (objectClass==='PDMAT'?'零部件':'文档')+'详细：'+(objectName||objectCode)+' 【版本 '+objectVersion+'】' }}</span>
    </div>
    <el-card shadow="never">
      <el-tabs v-model="activeTab" type="border-card">
        <!-- 属性 -->
        <el-tab-pane label="属性" name="attrs">
          <div class="attrs-layout" v-loading="attrsLoading">
            <!-- 左侧图片区域 -->
            <div class="attrs-image">
              <el-image :src="imageUrl" style="width:250px;height:250px" fit="contain">
                <template #error>
                  <div class="image-placeholder">
                    <span style="font-size:48px;color:#c0c4cc">🖼</span>
                    <span class="mt-2 text-gray-400">暂无图片</span>
                  </div>
                </template>
              </el-image>
              <div class="image-buttons">
                <el-button size="small" @click="handleSelectImage">
                  <span>📁 选择图片</span>
                </el-button>
                <el-button size="small" type="warning" @click="handlePreview">
                  <span>🔍 可视化</span>
                </el-button>
                <el-button size="small" type="success" @click="handlePasteImage">
                  <span>📋 粘贴</span>
                </el-button>
              </div>
              <!-- 缩略图文件选择 -->
              <input ref="thumbInputRef" type="file" accept="image/*" style="display:none" @change="onThumbSelected" />
            </div>
            <!-- 右侧属性列表 -->
            <div class="attrs-props">
              <!-- 基本属性 -->
              <div class="props-section">
                <div class="props-section-header">
                  <div class="props-section-title">基本属性</div>
                  <el-button type="primary" size="small" @click="openEditDialog">修改</el-button>
                </div>
                <el-descriptions :column="2" border size="small" v-if="mainColumns.length">
                  <el-descriptions-item v-for="col in mainColumns" :key="col.columnname" :label="col.chname" :span="1">
                    <el-tag v-if="col.columnname==='checkoutStatus'" size="small" :type="mainInfo[col.columnname]?'warning':'success'">
                      {{ mainInfo[col.columnname]?'检出':'检入' }}
                    </el-tag>
                    <el-tag v-else-if="col.columnname==='state'" size="small" :type="stateTagType(mainInfo[col.columnname])">
                      {{ stateMap[mainInfo[col.columnname]]||mainInfo[col.columnname]||'-' }}
                    </el-tag>
                    <span v-else-if="col.columnname==='fileClassCode'">{{ ddclNameMap[mainInfo[col.columnname]]||mainInfo[col.columnname]||'-' }}</span>
                    <span v-else-if="col.columnname==='iType'">{{ partClassMap[mainInfo[col.columnname]]||mainInfo[col.columnname]||'-' }}</span>
                    <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[mainInfo[col.columnname]]||mainInfo[col.columnname]||'-' }}</span>
                    <span v-else-if="isDateCol(col.columnname)&&mainInfo[col.columnname]">
                      {{ mainInfo[col.columnname]?.split('T')[0] }}
                    </span>
                    <span v-else>{{ mainInfo[col.columnname] ?? '-' }}</span>
                  </el-descriptions-item>
                </el-descriptions>
                <el-empty v-else description="暂无基本属性配置" :image-size="40" />
              </div>
              <!-- 版本属性 -->
              <div class="props-section">
                <div class="props-section-title">版本属性</div>
                <el-descriptions :column="2" border size="small" v-if="verColumns.length">
                  <el-descriptions-item v-for="col in verColumns" :key="col.columnname" :label="col.chname" :span="1">
                    <el-tag v-if="col.columnname==='state'" size="small" :type="stateTagType(verInfo[col.columnname])">
                      {{ stateMap[verInfo[col.columnname]]||verInfo[col.columnname]||'-' }}
                    </el-tag>
                    <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[verInfo[col.columnname]]||verInfo[col.columnname]||'-' }}</span>
                    <span v-else-if="isDateCol(col.columnname)&&verInfo[col.columnname]">
                      {{ verInfo[col.columnname]?.split('T')[0] }}
                    </span>
                    <span v-else>{{ verInfo[col.columnname] ?? '-' }}</span>
                  </el-descriptions-item>
                </el-descriptions>
                <el-empty v-else description="暂无版本属性配置" :image-size="40" />
              </div>
            </div>
          </div>
        </el-tab-pane>
        <!-- 附件 -->
        <el-tab-pane label="附件" name="attachment">
          <AttachmentPanel :ath-class="objectClass" :object-id="objectId" :object-version="objectVersion" />
        </el-tab-pane>
        <!-- 产品结构 -->
        <el-tab-pane label="产品结构" name="structure">
          <div v-loading="bomLoading">
            <div class="flex justify-between items-center mb-4">
              <span class="text-base font-medium">BOM结构</span>
              <el-button type="primary" size="small" :loading="bomRootCreating" :disabled="bomRootCreating" @click="handleBomAdd()">新增根节点</el-button>
            </div>
            <el-table v-if="bomTree.length" :data="bomTree" row-key="id" border stripe
              :tree-props="{ children: 'children', hasChildren: 'hasChildren' }"
              default-expand-all size="small">
              <el-table-column v-for="col in bomColumns" :key="col.columnname"
                :prop="col.columnname" :label="col.chname" :width="col.colwidth||100" show-overflow-tooltip>
                <template #default="{ row }">
                  <template v-if="col.columnname==='objectClass'">
                    {{ row.objectClass==='PDDFL'?'文档':row.objectClass==='PDMAT'?'零部件':row.objectClass||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='checkoutStatus'">
                    <el-tag size="small" :type="row.checkoutStatus?'warning':'success'">{{ row.checkoutStatus?'检出':'检入' }}</el-tag>
                  </template>
                  <template v-else-if="col.columnname==='state'">
                    <el-tag size="small" :type="stateTagType(row.state)">{{ stateMap[row.state]||row.state||'-' }}</el-tag>
                  </template>
                  <template v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">
                    {{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='fileClassCode'">
                    {{ ddclNameMap[row.fileClassCode]||row.fileClassCode||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='iType'">
                    {{ partClassMap[row.iType]||row.iType||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='thumbnailId'&&row.thumbnailId">
                    <el-image :src="getFileDownloadUrl(row.thumbnailId)" style="width:40px;height:40px" fit="cover" :preview-src-list="[getFileDownloadUrl(row.thumbnailId)]" preview-teleported :z-index="3000" />
                  </template>
                  <template v-else-if="col.columnname==='createDate'&&row[col.columnname]">
                    {{ row[col.columnname]?.split('T')[0]??'' }}
                  </template>
                  <span v-else>{{ row[col.columnname] ?? '-' }}</span>
                </template>
              </el-table-column>
              <el-table-column label="操作" width="200" fixed="right">
                <template #default="{ row }">
                  <el-button link type="primary" size="small" @click="handleBomAdd(row)">新增子项</el-button>
                  <el-button link type="warning" size="small" @click="handleBomEdit(row)">修改</el-button>
                  <el-button link type="danger" size="small" @click="handleBomDelete(row)">删除</el-button>
                </template>
              </el-table-column>
            </el-table>
            <el-empty v-else description="暂无BOM结构数据" :image-size="40" />
          </div>
        </el-tab-pane>
        <!-- 关联对象 -->
        <el-tab-pane label="关联对象" name="related">
          <div v-loading="relatedLoading">
            <div class="flex justify-between items-center mb-4">
              <span class="text-base font-medium">关联对象列表</span>
              <el-button type="primary" size="small" @click="handleRelatedAdd">新增关联</el-button>
            </div>
            <el-table v-if="relatedList.length" :data="relatedList" row-key="id" border stripe size="small">
              <el-table-column v-for="col in relatedColumns" :key="col.columnname"
                :prop="col.columnname" :label="col.chname" :width="col.colwidth||100" show-overflow-tooltip>
                <template #default="{ row }">
                  <template v-if="col.columnname==='partDocType'">
                    {{ relatedTypeMap[row.partDocType]||row.partDocType||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='checkoutStatus'||col.columnname==='checkoutStatusf'">
                    <el-tag size="small" :type="row[col.columnname]?'warning':'success'">{{ row[col.columnname]?'检出':'检入' }}</el-tag>
                  </template>
                  <template v-else-if="col.columnname==='state'||col.columnname==='statef'">
                    <el-tag size="small" :type="stateTagType(row[col.columnname])">{{ stateMap[row[col.columnname]]||row[col.columnname]||'-' }}</el-tag>
                  </template>
                  <template v-else-if="col.columnname==='isShowDetail'">
                    <el-tag size="small" :type="row.isShowDetail?'success':'info'">{{ row.isShowDetail?'是':'否' }}</el-tag>
                  </template>
                  <template v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'||col.columnname==='owerf'">
                    {{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='fileClassCode'">
                    {{ ddclNameMap[row.fileClassCode]||row.fileClassCode||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='iType'">
                    {{ partClassMap[row.iType]||row.iType||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='thumbnailId'||col.columnname==='thumbnailIdf'">
                    <el-image v-if="row[col.columnname]" :src="getFileDownloadUrl(row[col.columnname])" style="width:40px;height:40px" fit="cover" :preview-src-list="[getFileDownloadUrl(row[col.columnname])]" preview-teleported :z-index="3000" />
                    <span v-else>-</span>
                  </template>
                  <template v-else-if="isDateCol(col.columnname)&&row[col.columnname]">
                    {{ row[col.columnname]?.split('T')[0]??'' }}
                  </template>
                  <span v-else>{{ row[col.columnname] ?? '-' }}</span>
                </template>
              </el-table-column>
              <el-table-column label="操作" width="180" fixed="right">
                <template #default="{ row }">
                  <el-button link type="primary" size="small" @click="handleRelatedEdit(row)">修改</el-button>
                  <el-button link type="danger" size="small" @click="handleRelatedDelete(row)">删除</el-button>
                </template>
              </el-table-column>
            </el-table>
            <el-empty v-else description="暂无关联对象数据" :image-size="40" />
          </div>
        </el-tab-pane>
        <!-- 版本 -->
        <el-tab-pane label="版本" name="version">
          <div v-loading="versionLoading">
            <el-table v-if="versionList.length" :data="versionList" row-key="version" border stripe size="small">
              <el-table-column v-for="col in versionColumns" :key="col.columnname"
                :prop="col.columnname" :label="col.chname" :width="col.colwidth||100" show-overflow-tooltip>
                <template #default="{ row }">
                  <template v-if="col.columnname==='objectClass'">
                    {{ row.objectClass==='PDMAT'?'零部件':'文档' }}
                  </template>
                  <template v-else-if="col.columnname==='checkoutStatus'">
                    <el-tag size="small" :type="row.checkoutStatus?'warning':'success'">{{ row.checkoutStatus?'检出':'检入' }}</el-tag>
                  </template>
                  <template v-else-if="col.columnname==='state'">
                    <el-tag size="small" :type="stateTagType(row.state)">{{ stateMap[row.state]||row.state||'-' }}</el-tag>
                  </template>
                  <template v-else-if="col.columnname==='creator'">
                    {{ ausrMap[row.creator]||row.creator||'-' }}
                  </template>
                  <template v-else-if="col.columnname==='createDate'&&row.createDate">
                    {{ row.createDate?.split('T')[0]??'' }}
                  </template>
                  <template v-else-if="col.columnname==='thumbnailId'&&row.thumbnailId">
                    <el-image :src="getFileDownloadUrl(row.thumbnailId)" style="width:40px;height:40px" fit="cover" :preview-src-list="[getFileDownloadUrl(row.thumbnailId)]" preview-teleported :z-index="3000" />
                  </template>
                  <span v-else>{{ row[col.columnname] ?? '-' }}</span>
                </template>
              </el-table-column>
              <el-table-column label="操作" width="80" fixed="right">
                <template #default="{ row }">
                  <el-button link type="primary" size="small" @click="handleVersionDetail(row)">详细</el-button>
                </template>
              </el-table-column>
            </el-table>
            <el-empty v-else description="暂无版本历史数据" :image-size="40" />
          </div>
        </el-tab-pane>
      </el-tabs>
    </el-card>

    <!-- 可视化预览弹窗 -->
    <el-dialog v-model="showPreview" title="文件预览" width="90%" top="3vh" :close-on-click-modal="false">
      <div class="preview-container">
        <div v-if="previewType==='image'" class="preview-image-wrapper">
          <img :src="previewUrl" style="max-width:100%;max-height:70vh" />
        </div>
        <iframe v-else-if="previewType==='pdf'" :src="previewUrl" class="preview-iframe" />
        <iframe v-else-if="previewType==='office'" :src="officePreviewUrl" class="preview-iframe" />
        <div v-else class="preview-unsupported">
          <span style="font-size:48px">⚠</span>
          <p class="mt-4 text-gray-500">不支持的文件类型或文件无法预览</p>
          <p class="text-gray-400 text-sm">支持：图片、PDF、Office文档（docx/xlsx/pptx）</p>
          <p class="text-gray-400 text-sm">CAD/工程设计文件请下载后在本地查看</p>
          <el-button type="primary" class="mt-4" @click="downloadFile">下载文件</el-button>
        </div>
      </div>
    </el-dialog>

    <!-- 缩略图上传确认 -->
    <el-dialog v-model="showThumbDialog" title="上传缩略图" width="450px">
      <div class="text-center">
        <el-image v-if="thumbPreviewUrl" :src="thumbPreviewUrl" style="width:200px;height:200px" fit="contain" />
        <div class="mt-4">
          <el-input v-model="thumbFileName" placeholder="请输入文件名称（如：减速机缩略图.png）" clearable />
        </div>
      </div>
      <template #footer>
        <el-button @click="showThumbDialog=false">取消</el-button>
        <el-button type="primary" :loading="thumbUploading" @click="doThumbUpload">确认上传</el-button>
      </template>
    </el-dialog>

    <!-- BOM 新增/编辑弹窗 -->
    <el-dialog v-model="showBomDialog" :title="bomEditId?'修改BOM节点':'新增BOM节点'" width="650px" @open="loadBomEditFields">
      <el-form ref="bomFormRef" :model="bomForm" label-width="100px" class="edit-form-grid">
        <template v-for="f in bomEditFields" :key="'bom-'+f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="bomFieldRules(f)">
            <el-select v-if="f.columnname==='objectClass'" v-model="bomForm.objectClass" clearable style="width:100%" :disabled="!!bomEditId">
              <el-option label="文档 (PDDFL)" value="PDDFL" />
              <el-option label="零部件 (PDMAT)" value="PDMAT" />
            </el-select>
            <div v-else-if="f.columnname==='objectId'" class="flex gap-2" style="width:100%">
              <el-input v-model="bomForm.objectName" readonly :placeholder="bomForm.objectId?'已选择 ID:'+bomForm.objectId:'请选择对象'" style="flex:1" />
              <el-button :disabled="!!bomEditId" @click="openBomSelectDialog" style="height:32px">选择</el-button>
            </div>
            <el-select v-else-if="f.columnname==='objectVersion'" v-model="bomForm.objectVersion" clearable filterable style="width:100%" :disabled="!!bomEditId||!bomForm.objectId">
              <el-option v-for="v in bomVersionList" :key="v" :label="v" :value="v" />
            </el-select>
            <el-input-number v-else-if="f.columnname==='quantity'" v-model="bomForm.quantity" :min="0" style="width:100%" />
            <el-input-number v-else-if="f.columnname==='linesNo'" v-model="bomForm.linesNo" :min="1" style="width:100%" />
            <el-input v-else v-model="bomForm[f.columnname]" :readonly="f.isreadonly||f.columnname==='pid'" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="showBomDialog=false">取消</el-button>
        <el-button type="primary" :loading="bomSubmitting" @click="handleBomSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- 对象选择弹窗（从 PDMAT 或 PDDFL 选择） -->
    <el-dialog v-model="showBomSelectDialog" :title="'选择'+(bomForm.objectClass==='PDMAT'?'零部件':'文档')" width="900px" @open="loadBomSelectList">
      <div class="mb-4 text-sm text-gray-500">点击行选中对象（已自动过滤自身和会产生循环引用的对象）</div>
      <el-table :data="bomSelectList" border stripe highlight-current-row size="small"
        @row-click="onBomSelectRow" height="400">
        <el-table-column width="50">
          <template #default="{ row }">
            <el-radio :model-value="bomSelectPicked?.id" :value="row.id" @change="onBomSelectRow(row)"><span></span></el-radio>
          </template>
        </el-table-column>
        <el-table-column v-for="col in bomSelectColumns" :key="col.columnname"
          :prop="col.columnname" :label="col.chname" :width="col.colwidth||120" show-overflow-tooltip>
          <template #default="{ row }">
            <template v-if="col.columnname==='checkoutStatus'">
              <el-tag size="small" :type="row.checkoutStatus?'warning':'success'">{{ row.checkoutStatus?'检出':'检入' }}</el-tag>
            </template>
            <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
            <span v-else-if="col.columnname==='fileClassCode'">{{ ddclNameMap[row.fileClassCode]||row.fileClassCode||'-' }}</span>
            <span v-else-if="col.columnname==='iType'">{{ partClassMap[row.iType]||row.iType||'-' }}</span>
            <span v-else-if="col.columnname==='createDate'||col.columnname==='updateDate'">{{ row[col.columnname]?.split('T')[0]??'-' }}</span>
            <span v-else>{{ row[col.columnname] ?? '-' }}</span>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="showBomSelectDialog=false">取消</el-button>
        <el-button type="primary" :disabled="!bomSelectPicked" @click="confirmBomSelect">确定选择</el-button>
      </template>
    </el-dialog>

    <!-- 关联对象 新增/编辑弹窗（ACLN 驱动） -->
    <el-dialog v-model="showRelatedDialog" :title="relatedEditId?'修改关联对象':'新增关联对象'" width="650px" @open="loadRelatedEditFields">
      <el-form ref="relatedFormRef" :model="relatedForm" label-width="110px" class="edit-form-grid">
        <template v-for="f in relatedEditFields" :key="'rel-'+f.columnname">
          <el-form-item v-if="f.columnname==='pdmatId'||f.columnname==='pddflId'" :label="f.chname" :prop="f.columnname" :rules="relatedFieldRules(f)">
            <div class="flex gap-2" style="width:100%">
              <el-input :model-value="relatedIdDisplay(f.columnname)" readonly :placeholder="isRelatedFieldLocked(f)?'自动填入':'请选择对象'" style="flex:1" />
              <el-button v-if="!isRelatedFieldLocked(f)&&!relatedEditId" @click="openRelatedSelectDialog(f.columnname)" style="height:32px">选择</el-button>
            </div>
          </el-form-item>
          <el-form-item v-if="f.columnname==='pdmatVersion'||f.columnname==='pddflVersion'" :label="f.chname" :prop="f.columnname" :rules="relatedFieldRules(f)">
            <el-select v-if="!isRelatedFieldLocked(f)&&relatedVersionList.length" v-model="relatedForm[f.columnname]" clearable filterable style="width:100%">
              <el-option v-for="v in relatedVersionList" :key="v" :label="v" :value="v" />
            </el-select>
            <el-input v-else v-model="relatedForm[f.columnname]" :readonly="true" :placeholder="isRelatedFieldLocked(f)?'自动填入':(relatedVersionList.length?'请选择版本':'请先选择对象')" />
          </el-form-item>
          <el-form-item v-if="f.columnname==='docName'" :label="f.chname" :prop="f.columnname" :rules="relatedFieldRules(f)">
            <el-input v-model="relatedForm[f.columnname]" readonly placeholder="选择对象后自动填入" />
          </el-form-item>
          <el-form-item v-if="f.columnname==='partDocType'" :label="f.chname" :prop="f.columnname" :rules="relatedFieldRules(f)">
            <el-select v-model="relatedForm.partDocType" clearable style="width:100%" :disabled="f.isreadonly||!!relatedEditId">
              <el-option v-for="d in relatedTypeList" :key="d.dicCode" :label="d.dicName" :value="d.dicCode" />
            </el-select>
          </el-form-item>
          <el-form-item v-if="relatedNormalFields.has(f.columnname)" :label="f.chname" :prop="f.columnname" :rules="relatedFieldRules(f)">
            <el-switch v-if="f.columnname==='isShowDetail'" v-model="relatedForm.isShowDetail" :disabled="f.isreadonly" />
            <el-date-picker v-else-if="f.columnname==='createDate'" v-model="relatedForm.createDate" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="relatedForm[f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="showRelatedDialog=false">取消</el-button>
        <el-button type="primary" :loading="relatedSubmitting" @click="handleRelatedSubmit">确定</el-button>
      </template>
    </el-dialog>

    <!-- 关联对象选择弹窗（从 PDMAT 或 PDDFL 选择） -->
    <el-dialog v-model="showRelatedSelectDialog" :title="'选择'+(relatedSelectType==='pdmatId'?'零部件':'文档')" width="900px" @open="loadRelatedSelectList">
      <div class="mb-4 text-sm text-gray-500">点击行选中对象（已关联的对象已排除）</div>
      <el-table :data="relatedSelectList" border stripe highlight-current-row size="small"
        @row-click="onRelatedSelectRow" height="400">
        <el-table-column width="50">
          <template #default="{ row }">
            <el-radio :model-value="relatedSelectPicked?.id" :value="row.id" @change="onRelatedSelectRow(row)"><span></span></el-radio>
          </template>
        </el-table-column>
        <el-table-column v-for="col in relatedSelectColumns" :key="col.columnname"
          :prop="col.columnname" :label="col.chname" :width="col.colwidth||120" show-overflow-tooltip>
          <template #default="{ row }">
            <template v-if="col.columnname==='checkoutStatus'">
              <el-tag size="small" :type="row.checkoutStatus?'warning':'success'">{{ row.checkoutStatus?'检出':'检入' }}</el-tag>
            </template>
            <span v-else-if="col.columnname==='owner'||col.columnname==='creator'||col.columnname==='updator'">{{ ausrMap[row[col.columnname]]||row[col.columnname]||'-' }}</span>
            <span v-else-if="col.columnname==='fileClassCode'">{{ ddclNameMap[row.fileClassCode]||row.fileClassCode||'-' }}</span>
            <span v-else-if="col.columnname==='iType'">{{ partClassMap[row.iType]||row.iType||'-' }}</span>
            <span v-else-if="col.columnname==='createDate'||col.columnname==='updateDate'">{{ row[col.columnname]?.split('T')[0]??'-' }}</span>
            <span v-else>{{ row[col.columnname] ?? '-' }}</span>
          </template>
        </el-table-column>
      </el-table>
      <template #footer>
        <el-button @click="showRelatedSelectDialog=false">取消</el-button>
        <el-button type="primary" :disabled="!relatedSelectPicked" @click="confirmRelatedSelect">确定选择</el-button>
      </template>
    </el-dialog>

    <!-- 修改属性弹窗 — ACLN 驱动，复用产品库详情新增弹窗模式 -->
    <el-dialog v-model="showEditDialog" :title="'修改'+(objectClass==='PDMAT'?'零部件':'文档')+'属性'" width="750px" @open="loadEditFields">
      <el-form ref="editFormRef" :model="editForm" label-width="110px" class="edit-form-grid">
        <!-- 主表字段 -->
        <template v-for="f in editMainFields" :key="'em-'+f.columnname">
          <el-form-item :label="f.chname" :prop="f.columnname" :rules="editFieldRules(f)">
            <el-switch v-if="editBoolFields.has(f.columnname)" v-model="editForm[f.columnname]" :disabled="f.isreadonly||isEditFieldLocked(f)" />
            <el-select v-else-if="f.columnname==='fileClassCode'" v-model="editForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly||isEditFieldLocked(f)">
              <el-option v-for="d in ddclList" :key="d.fileClassCode" :label="d.fileClassCode+' '+d.fileClassName" :value="d.fileClassCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='iType'" v-model="editForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly||isEditFieldLocked(f)">
              <el-option v-for="d in partClassList" :key="d.dicCode" :label="d.dicName" :value="d.dicCode" />
            </el-select>
            <el-select v-else-if="f.columnname==='owner'||f.columnname==='creator'" v-model="editForm[f.columnname]" clearable filterable style="width:100%" :disabled="f.isreadonly||isEditFieldLocked(f)">
              <el-option v-for="u in ausrList" :key="u.account" :label="u.accountName||u.account" :value="u.account" />
            </el-select>
            <el-date-picker v-else-if="editDateFields.has(f.columnname)" v-model="editForm[f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly||isEditFieldLocked(f)" />
            <el-input v-else v-model="editForm[f.columnname]" :readonly="f.isreadonly||isEditFieldLocked(f)" />
          </el-form-item>
        </template>
        <!-- 版本表字段（ver_ 前缀） -->
        <template v-for="f in editVerFields" :key="'ev-'+f.columnname">
          <el-form-item :label="f.chname" :prop="'ver_'+f.columnname" :rules="editFieldRules(f)">
            <el-date-picker v-if="editDateFields.has(f.columnname)" v-model="editForm['ver_'+f.columnname]" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" style="width:100%" :readonly="f.isreadonly" />
            <el-input v-else v-model="editForm['ver_'+f.columnname]" :readonly="f.isreadonly" />
          </el-form-item>
        </template>
      </el-form>
      <template #footer>
        <el-button @click="showEditDialog=false">取消</el-button>
        <el-button type="primary" :loading="editSubmitting" @click="handleEditSubmit">确定</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
defineOptions({ name: "ProductObjectDetail" });
import { ref, reactive, computed, onMounted, onActivated, watch } from "vue";
import { useRoute, useRouter } from "vue-router";
import { handleAliveRoute } from "@/router/utils";
import { useMultiTagsStoreHook } from "@/store/modules/multiTags";
import { ElMessage, ElMessageBox, type FormInstance } from "element-plus";
import { http } from "@/utils/http";
import { getToken } from "@/utils/auth";
import { camelName, toCamelKeys } from "@/utils/camelCase";
import AttachmentPanel from "@/components/AttachmentPanel/index.vue";

const route = useRoute();
const router = useRouter();
const OBJECT_DETAIL_KEY = "product-object-detail";

function getSavedObjectDetail(): any {
  try {
    const saved = sessionStorage.getItem(OBJECT_DETAIL_KEY);
    return saved ? JSON.parse(saved) : {};
  } catch { return {}; }
}
function saveObjectDetail(obj: any) {
  sessionStorage.setItem(OBJECT_DETAIL_KEY, JSON.stringify(obj));
}

const saved = getSavedObjectDetail();
const objectId = Number(route.query.objectId || saved.objectId);
const objectClass = ((route.query.objectClass || saved.objectClass) as string) || "";
const objectVersion = ((route.query.objectVersion || saved.objectVersion) as string) || "";
const objectName = ((route.query.objectName || saved.objectName) as string) || "";
const objectCode = ((route.query.objectCode || saved.objectCode) as string) || "";

const activeTab = ref("attrs");
const bomTree = ref<any[]>([]);
const bomColumns = ref<any[]>([]);
const bomLoading = ref(false);
const objectInfo = ref<any>(null);
const attrsLoading = ref(false);

// 基本属性 & 版本属性
const mainTable = computed(() => objectClass === "PDMAT" ? "PDMAT" : "PDDFL");
const verTable = computed(() => objectClass === "PDMAT" ? "PDMVE" : "PDDVE");
const mainColumns = ref<any[]>([]);
const verColumns = ref<any[]>([]);
const mainInfo = ref<any>({});
const verInfo = ref<any>({});
const imageUrl = ref("");

const stateMap = ref<Record<string,string>>({});
const ausrMap = ref<Record<string,string>>({});
const ausrList = ref<any[]>([]);
const ddclNameMap = ref<Record<string,string>>({});
const ddclList = ref<any[]>([]);
const partClassMap = ref<Record<string,string>>({});
const partClassList = ref<any[]>([]);

function stateTagType(code: string) {
  if (!code) return "";
  const name = ((stateMap.value[code] || code) || "").toLowerCase();
  if (name.includes("发布")) return "success";
  if (name.includes("作废")) return "danger";
  if (name.includes("归档")) return "info";
  if (name.includes("工作")) return "warning";
  return "";
}

const dateFields = new Set(["createDate","updateDate","CreateDate","UpdateDate"]);
function isDateCol(n:string) { return dateFields.has(n); }

// toCamelKeys / camelName 已统一使用 @/utils/camelCase（匹配 .NET 序列化规则）

async function loadData() {
  attrsLoading.value = true;
  try {
    // 加载状态字典 & 用户/分类映射
    const [stR, usrR, ddclR, adicR] = await Promise.all([
      http.get<any>("/api/ADIC", { params: { pageSize: 500, dicClass: "生命周期状态" } }),
      http.get<any>("/api/AUSR", { params: { pageSize: 9999 } }),
      http.get<any>("/api/DDCL", { params: { pageSize: 999 } }),
      http.get<any>("/api/ADIC", { params: { pageSize: 500, dicClass: "零部件分类" } })
    ]);
    if (stR.code === 200) {
      const m: Record<string,string>={};
      (stR.data.items||[]).forEach((d:any)=>m[d.dicCode]=d.dicName);
      stateMap.value = m;
    }
    if (usrR.code === 200) {
      ausrList.value = usrR.data.items || [];
      const m: Record<string,string>={};
      ausrList.value.forEach((u:any)=>m[u.account]=u.accountName||u.account);
      ausrMap.value = m;
    }
    if (ddclR.code === 200) {
      ddclList.value = ddclR.data.items || [];
      const m: Record<string,string>={};
      ddclList.value.forEach((d:any)=>m[d.fileClassCode]=d.fileClassName);
      ddclNameMap.value = m;
    }
    if (adicR.code === 200) {
      partClassList.value = adicR.data.items || [];
      const m: Record<string,string>={};
      partClassList.value.forEach((d:any)=>m[d.dicCode]=d.dicName);
      partClassMap.value = m;
    }
    // 加载基本属性 ACLN 配置
    try {
      const cfgR = await http.get<any>("/api/ACLN", { params: { pageSize: 500, tableName: mainTable.value } });
      if (cfgR.code === 200) {
        mainColumns.value = (cfgR.data.items || [])
          .sort((a:any,b:any) => (a.displayindex ?? 0) - (b.displayindex ?? 0))
          .map((c:any) => ({
            ...c,
            columnname: camelName(c.columnname||c.columnName||""),
            chname: c.chname||c.chName||""
          }));
      }
    } catch { mainColumns.value = []; }
    // 加载版本属性 ACLN 配置
    try {
      const verCfgR = await http.get<any>("/api/ACLN", { params: { pageSize: 500, tableName: verTable.value } });
      if (verCfgR.code === 200) {
        verColumns.value = (verCfgR.data.items || [])
          .sort((a:any,b:any) => (a.displayindex ?? 0) - (b.displayindex ?? 0))
          .map((c:any) => ({
            ...c,
            columnname: camelName(c.columnname||c.columnName||""),
            chname: c.chname||c.chName||""
          }));
      }
    } catch { verColumns.value = []; }

    if (objectClass === "PDMAT") {
      // PDMAT: 用 GetById 获取完整主表实体（含 Remark 等列表接口不返回的字段）
      try {
        const mainR = await http.get<any>(`/api/${mainTable.value}/${objectId}`);
        if (mainR.code === 200) {
          mainInfo.value = toCamelKeys(mainR.data || {});
        }
      } catch { mainInfo.value = {}; }
      // 列表接口获取版本信息（state + lastVersion 来自 PDMVE JOIN）
      try {
        const listR = await http.get<any>(`/api/${mainTable.value}`, { params: { pageSize: 1, keyword: objectCode } });
        if (listR.code === 200 && listR.data?.items?.length > 0) {
          const item = toCamelKeys(listR.data.items[0]);
          verInfo.value = {
            state: item.state,
            version: item.lastVersion,
            lastVersion: item.lastVersion
          };
        }
      } catch { verInfo.value = {}; }
      // 补充查询 PDMVE 获取版本记录 ID 及完整字段
      try {
        const verR = await http.get<any>(`/api/${verTable.value}`, { params: { pageSize: 1, pdmatId: objectId } });
        if (verR.code === 200 && verR.data?.items?.length > 0) {
          const ve = toCamelKeys(verR.data.items[0]);
          verInfo.value = { ...verInfo.value, ...ve };
        }
      } catch { /* 非关键路径 */ }
    } else {
      // PDDFL: GetById 获取主表完整数据
      try {
        const mainR = await http.get<any>(`/api/${mainTable.value}/${objectId}`);
        if (mainR.code === 200) {
          mainInfo.value = toCamelKeys(mainR.data || {});
        }
      } catch { mainInfo.value = {}; }
      // 从主表兜底版本基础信息
      verInfo.value = {
        state: mainInfo.value?.state ?? null,
        version: mainInfo.value?.lastVersion ?? null,
        lastVersion: mainInfo.value?.lastVersion ?? null
      };
      // 列表接口获取版本数据（后端 GetPaged 已 JOIN PDDVE 返回 state + lastVersion）
      try {
        const keyword = objectCode || mainInfo.value?.fileNo || mainInfo.value?.fileName || "";
        const listR = await http.get<any>(`/api/${mainTable.value}`, { params: { pageSize: 1, keyword } });
        if (listR.code === 200 && listR.data?.items?.length > 0) {
          const item = toCamelKeys(listR.data.items[0]);
          if (item.state) verInfo.value.state = item.state;
          if (item.lastVersion) { verInfo.value.version = item.lastVersion; verInfo.value.lastVersion = item.lastVersion; }
        }
      } catch { /* 非关键路径 */ }
      // 补充 PDDVE 详细信息（缩略图等）
      try {
        const verR = await http.get<any>(`/api/${verTable.value}`, { params: { pageSize: 1, pddflId: objectId } });
        if (verR.code === 200 && verR.data?.items?.length > 0) {
          const ve = toCamelKeys(verR.data.items[0]);
          verInfo.value = { ...verInfo.value, ...ve };
          if (ve.thumbnailId) imageUrl.value = getFileDownloadUrl(ve.thumbnailId);
        }
      } catch { /* 非关键路径 */ }
    }
    // 缩略图：优先从 verInfo.thumbnailId 加载
    if (!imageUrl.value && verInfo.value.thumbnailId) {
      imageUrl.value = getFileDownloadUrl(verInfo.value.thumbnailId);
    }
    // 若 ACLN 未配置版本列，则从 verInfo 实际字段动态生成（排除二进制/内部字段）
    if (verColumns.value.length === 0 && Object.keys(verInfo.value).length > 0) {
      const excludeKeys = new Set(["fileContent", "c1","c2","c3","c4","c5","c6","c7","c8","c9"]);
      verColumns.value = Object.keys(verInfo.value)
        .filter(k => !excludeKeys.has(k) && verInfo.value[k] !== undefined && verInfo.value[k] !== null)
        .map(k => ({ columnname: k, chname: k }));
    }

    // 加载对象视图数据（兼容）
    try {
      const viewR = await http.get<any>("/api/PDDIROBJVIEW", { params: { pageSize: 1, keyword: objectCode } });
      if (viewR.code === 200 && (viewR.data.items||[]).length > 0) {
        objectInfo.value = toCamelKeys(viewR.data.items[0]);
      } else {
        objectInfo.value = { objectId, objectClass, objectName, objectCode, objectVersion };
      }
    } catch { objectInfo.value = {}; }
  } finally {
    attrsLoading.value = false;
    // 持久化对象信息到 sessionStorage，标签切换恢复时使用
    saveObjectDetail({ objectId, objectClass, objectVersion, objectName, objectCode });
  }
  loadBomColumns();
  await loadBomData();
  loadRelatedColumns();
}

async function enrichBomNodes(nodes: any[]) {
  const docIds: number[]=[], partIds: number[]=[];
  const collect = (list: any[])=>{ list.forEach(n=>{
    if(n.objectClass==='PDDFL') docIds.push(n.objectId);
    else if(n.objectClass==='PDMAT') partIds.push(n.objectId);
    if(n.children?.length) collect(n.children);
  });};
  collect(nodes);
  const [docMap, partMap] = await Promise.all([
    docIds.length>0 ? http.get<any>("/api/PDDFL",{params:{pageSize:9999}}).then(r=>r.code===200?new Map((r.data.items||[]).map((d:any)=>[d.id,d.fileName||d.fileNo])):new Map()).catch(()=>new Map()) : Promise.resolve(new Map()),
    partIds.length>0 ? http.get<any>("/api/PDMAT",{params:{pageSize:9999}}).then(r=>r.code===200?new Map((r.data.items||[]).map((p:any)=>[p.id,p.iName||p.iCode])):new Map()).catch(()=>new Map()) : Promise.resolve(new Map())
  ]);
  const apply = (list: any[])=>{ list.forEach(n=>{
    n.objectName = n.objectClass==='PDDFL'?docMap.get(n.objectId)||'文档#'+n.objectId : n.objectClass==='PDMAT'?partMap.get(n.objectId)||'零部件#'+n.objectId : '对象#'+n.objectId;
    if(n.children?.length) apply(n.children);
  });};
  apply(nodes);
}

// ====== BOM 产品结构 (CRUD) ======
const showBomDialog = ref(false);
const bomEditId = ref(0);
const bomParentId = ref(0);
const bomSubmitting = ref(false);
const bomFormRef = ref<FormInstance>();
const bomEditFields = ref<any[]>([]);
const bomForm = reactive<Record<string,any>>({ quantity: 1, linesNo: 10, objectClass: '' });

const bomViewTable = computed(() => objectClass === "PDMAT" ? "pdbomviewforpdmat" : "pdbomviewforpddfl");
const bomViewApi = computed(() => objectClass === "PDMAT" ? "/api/PDBOMViewPDMAT" : "/api/PDBOMViewPDDFL");

// ====== 关联对象 (PDPTD View) ======
const relatedViewTable = computed(() => objectClass === "PDMAT" ? "pdptdviewforpdmat" : "pdptdviewforpddfl");
const relatedViewApi = computed(() => objectClass === "PDMAT" ? "/api/PDPTDViewPDMAT" : "/api/PDPTDViewPDDFL");
const relatedFilterParam = computed(() => objectClass === "PDMAT" ? "pdmatId" : "pddflId");
const relatedLoading = ref(false);
const relatedList = ref<any[]>([]);
const relatedColumns = ref<any[]>([]);
const showRelatedDialog = ref(false);
const relatedEditId = ref(0);
const relatedSubmitting = ref(false);
const relatedFormRef = ref<FormInstance>();
const relatedEditFields = ref<any[]>([]);
const relatedForm = reactive<Record<string,any>>({});
const relatedTypeList = ref<any[]>([]);
const relatedTypeMap = computed(() => {
  const m: Record<string,string> = {};
  relatedTypeList.value.forEach((d:any) => m[d.dicCode] = d.dicName);
  return m;
});
const showRelatedSelectDialog = ref(false);
const relatedSelectType = ref<'pdmatId'|'pddflId'>('pdmatId');
const relatedSelectList = ref<any[]>([]);
const relatedSelectColumns = ref<any[]>([]);
const relatedSelectPicked = ref<any>(null);
const relatedVersionList = ref<string[]>([]);

// ====== 版本历史 ======
const versionLoading = ref(false);
const versionList = ref<any[]>([]);
const versionColumns = ref<any[]>([]);

async function loadBomColumns() {
  try {
    // 先尝试从视图 ACLN 加载，若没有则触发自动导入
    let r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: bomViewTable.value } });
    if (!r.data?.items?.length) {
      // 触发 table-config 自动导入视图列
      await http.get<any>(`${bomViewApi.value}/table-config`);
      r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: bomViewTable.value } });
    }
    if (!r.data?.items?.length) r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "PDBOM" } });
    if (r.code === 200) {
      bomColumns.value = (r.data.items||[])
        .filter((c:any) => c.isvisable)
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({ ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"" }));
    }
  } catch { bomColumns.value = []; }
}

async function loadBomEditFields() {
  const savedClass = bomForm.objectClass; // 保留 handleBomAdd 设置的 objectClass
  Object.keys(bomForm).forEach(k => delete bomForm[k]);
  if (bomEditId.value) {
    Object.assign(bomForm, { ...bomFormDefaults(), objectClass: '', quantity: 1 });
    try {
      const r = await http.get<any>(`/api/PDBOM/${bomEditId.value}`);
      if (r.code === 200) {
        const d = toCamelKeys(r.data||{});
        Object.assign(bomForm, d);
      }
    } catch { /* ignore */ }
  } else {
    // 新增节点：恢复 objectClass（handleBomAdd 已按页面类型设置默认值）
    Object.assign(bomForm, bomFormDefaults(), { objectClass: savedClass || objectClass });
  }
  try {
    const r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "PDBOM" } });
    if (r.code === 200) {
      bomEditFields.value = (r.data.items||[])
        .filter((c:any) => {
          const cn = camelName(c.columnname||c.columnName||"");
          const isReadonly = c.isreadonly||c.isReadonly||false;
          if (!c.isvisable) return false;
          if (isReadonly) return false;
          if (cn==='id'||cn==='pid'||cn==='creator'||cn==='createdate') return false;
          return true;
        })
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({
          ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"",
          isreadonly: c.isreadonly||false, isnotnull: c.isnotnull||c.isNotNull||false
        }));
    }
  } catch { bomEditFields.value = []; }
}

function bomFormDefaults() { return { quantity: 1, objectClass: '', objectId: '', objectVersion: '', relativePath: '' }; }
function bomFieldRules(f:any) {
  if (f.columnname==='pid' || f.isreadonly) return [];
  return f.isnotnull ? [{ required: true, message: f.chname+'不能为空', trigger: 'blur' }] : [];
}

async function handleBomAdd(parent?: any) {
  if (!parent) {
    if (bomRootCreating.value) return;
    bomRootCreating.value = true;
    try {
      const checkR = await http.get<any>("/api/PDBOM", {
        params: { objectId: String(objectId), objectClass, objectVersion, pageSize: 1 }
      });
      if (checkR.code === 200 && (checkR.data?.total || 0) > 0) {
        ElMessage.warning("已存在根节点，不能重复添加");
        return;
      }
      await ElMessageBox.confirm('将当前对象添加为BOM顶级节点？', '确认', { type: 'info' });
      const p: any = { ObjectId: String(objectId), ObjectClass: objectClass, ObjectVersion: objectVersion, Quantity: 1, PId: null };
      const res = await http.request<any>("post", "/api/PDBOM", { data: p });
      if (res.code === 200) { ElMessage.success("根节点已添加"); loadBomData(); }
      else ElMessage.error(res.message||"添加失败");
    } catch { /* 取消或异常 */ }
    finally { bomRootCreating.value = false; }
    return;
  }
  // 新增子项：打开弹窗选择对象
  bomEditId.value = 0;
  bomParentId.value = parent.id;
  Object.assign(bomForm, bomFormDefaults());
  bomForm.objectClass = objectClass;
  showBomDialog.value = true;
}

function handleBomEdit(row: any) {
  bomEditId.value = row.id;
  bomParentId.value = 0;
  showBomDialog.value = true;
  // 编辑时加载版本列表
  if (row.objectId) loadBomVersions(row.objectId);
}

async function handleBomDelete(row: any) {
  try {
    await ElMessageBox.confirm(`确定删除此BOM节点及其子节点？`, "删除确认", { type: "warning" });
    const r = await http.request<any>("delete", `/api/PDBOM/${row.id}`);
    if (r.code === 200) { ElMessage.success("删除成功"); loadBomData(); }
    else ElMessage.error(r.message||"删除失败");
  } catch { /* cancel */ }
}

async function handleBomSubmit() {
  const valid = await bomFormRef.value?.validate().catch(() => false);
  if (!valid) return;
  bomSubmitting.value = true;
  try {
    // 仅提取 PDBOM 实体字段（排除 objectName/objectCode 等视图字段）
    const bomEntityFields = new Set(["id","pid","objectid","objectclass","objectversion","quantity","relativepath","remark"]);
    const p: any = {};
    for (const k of Object.keys(bomForm)) {
      if (!bomEntityFields.has(k.toLowerCase())) continue;
      p[k[0]?.toUpperCase()+k.slice(1)] = (bomForm as any)[k];
    }
    // 新增子项时：PId 由 bomParentId 决定（不在表单中）
    if (!bomEditId.value) {
      p['PId'] = bomParentId.value || null;
    }
    const res = bomEditId.value
      ? await http.request<any>("put", `/api/PDBOM/${bomEditId.value}`, { data: p })
      : await http.request<any>("post", "/api/PDBOM", { data: p });
    if (res.code === 200) {
      ElMessage.success(bomEditId.value?"修改成功":"新增成功");
      showBomDialog.value = false;
      loadBomData();
    } else {
      ElMessage.error(res.message||"保存失败");
    }
  } catch (e:any) { ElMessage.error(e?.message||"请求异常"); }
  finally { bomSubmitting.value = false; }
}

// ====== BOM 对象选择 ======
const showBomSelectDialog = ref(false);
const bomSelectList = ref<any[]>([]);
const bomSelectColumns = ref<any[]>([]);
const bomSelectPicked = ref<any>(null);
const bomVersionList = ref<string[]>([]);

async function openBomSelectDialog() {
  showBomSelectDialog.value = true;
  bomSelectPicked.value = null;
}

async function loadBomSelectList() {
  try {
    const selTable = bomForm.objectClass === "PDMAT" ? "PDMAT" : "PDDFL";
    const [cfgR, listR] = await Promise.all([
      http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: selTable } }),
      http.get<any>(`/api/${selTable}`, { params: { pageSize: 500 } })
    ]);
    if (cfgR.code === 200) {
      bomSelectColumns.value = (cfgR.data.items||[])
        .filter((c:any) => c.isvisable)
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({ ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"" }));
    }
    if (listR.code === 200) {
      let items = (listR.data.items||[]).map(toCamelKeys);
      const excludeIds = new Set<string>();
      // 过滤1：排除当前页面对象自身
      excludeIds.add(String(objectId));
      if (bomParentId.value) {
        // 过滤2：排除父级链上所有节点的 objectId（防止循环引用）
        const ancestorIds = await getBomAncestorIds(bomParentId.value);
        ancestorIds.forEach(id => excludeIds.add(String(id)));
        // 过滤3：找到父节点，排除父节点的 objectId（不能把自己设为子项）
        const parentNode = findBomNode(bomTree.value, bomParentId.value);
        if (parentNode && parentNode.objectId) {
          excludeIds.add(String(parentNode.objectId));
        }
        // 过滤4：排除父节点下已存在的子节点（避免重复添加）
        if (parentNode?.children) {
          parentNode.children.forEach((c: any) => {
            if (c.objectId) excludeIds.add(String(c.objectId));
          });
        }
      } else {
        // 新增根节点：排除已存在的顶层对象
        bomTree.value.forEach((n:any) => {
          if (n.objectId) excludeIds.add(String(n.objectId));
        });
      }
      items = items.filter((x:any) => !excludeIds.has(String(x.id)));
      bomSelectList.value = items;
    }
  } catch { bomSelectList.value = []; }
}

// 在 BOM 树中查找指定 ID 的节点
function findBomNode(nodes: any[], targetId: number): any | null {
  for (const n of nodes) {
    if (n.id === targetId) return n;
    if (n.children?.length) {
      const found = findBomNode(n.children, targetId);
      if (found) return found;
    }
  }
  return null;
}

// 获取某个 BOM 节点的所有祖先 objectId
async function getBomAncestorIds(bomNodeId: number): Promise<number[]> {
  const ancestors: number[] = [];
  // 通过 BOM 树向上追溯
  const findAncestors = (nodes: any[], targetId: number, path: number[]): boolean => {
    for (const n of nodes) {
      if (n.id === targetId) return true;
      if (n.children?.length && findAncestors(n.children, targetId, path)) {
        path.push(n.objectId);
        return true;
      }
    }
    return false;
  };
  findAncestors(bomTree.value, bomNodeId, ancestors);
  return ancestors;
}

async function onBomSelectRow(row: any) {
  bomSelectPicked.value = row;
}

async function confirmBomSelect() {
  if (!bomSelectPicked.value) return;
  const row = bomSelectPicked.value;
  // 填入 objectId 和显示名称
  bomForm.objectId = String(row.id);
  const isPart = bomForm.objectClass === "PDMAT";
  bomForm.objectName = (isPart ? (row.iName||row.iCode) : (row.fileName||row.fileNo)) || ('#'+row.id);
  bomForm.objectCode = isPart ? (row.iCode||row.iName) : (row.fileNo||row.fileName);
  showBomSelectDialog.value = false;
  // 加载该对象的版本列表
  await loadBomVersions(row.id);
}

async function loadBomVersions(selObjectId: any) {
  try {
    const verTableName = bomForm.objectClass === "PDMAT" ? "PDMVE" : "PDDVE";
    const paramName = bomForm.objectClass === "PDMAT" ? "pdmatId" : "pddflId";
    const r = await http.get<any>(`/api/${verTableName}`, { params: { pageSize: 999, [paramName]: selObjectId } });
    if (r.code === 200) {
      bomVersionList.value = (r.data.items||[]).map((v:any) => v.version||v.Version||"").filter(Boolean);
      // 默认选第一个版本
      if (bomVersionList.value.length > 0 && !bomForm.objectVersion) {
        bomForm.objectVersion = bomVersionList.value[0];
      }
    }
  } catch { bomVersionList.value = []; }
}

async function loadBomData() {
  bomLoading.value = true;
  try {
    // 优先从视图取数据（含 ObjectName），失败或为空回退 PDBOM 表
    let fromView = false;
    try {
      const r = await http.get<any>(`${bomViewApi.value}/tree`, { params: { objectId, objectClass, objectVersion } });
      if (r.code === 200 && r.data?.items?.length) {
        bomTree.value = r.data.items||[];
        fromView = true;
      }
    } catch { /* 视图不存在则回退 */ }
    if (!fromView) {
      const fallback = await http.get<any>("/api/PDBOM/tree", { params: { objectId, objectClass, objectVersion } });
      if (fallback.code === 200) { bomTree.value = fallback.data.items||[]; await enrichBomNodes(bomTree.value); }
    }
  } catch { bomTree.value = []; }
  finally { bomLoading.value = false; }
}

const bomRootCreating = ref(false); // 新增根节点防并发锁

// ====== 关联对象 CRUD ======
async function loadRelatedColumns() {
  // 预加载关联类型字典（供列表中文显示）
  if (relatedTypeList.value.length === 0) {
    try {
      const adicR = await http.get<any>("/api/ADIC", { params: { pageSize: 100, dicClass: "关联对象类型" } });
      if (adicR.code === 200) relatedTypeList.value = adicR.data.items || [];
    } catch { /* ignore */ }
  }
  try {
    let r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: relatedViewTable.value } });
    if (!r.data?.items?.length) {
      await http.get<any>(`${relatedViewApi.value}/table-config`);
      r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: relatedViewTable.value } });
    }
    if (r.code === 200) {
      relatedColumns.value = (r.data.items||[])
        .filter((c:any) => c.isvisable)
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({ ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"" }));
    }
  } catch { relatedColumns.value = []; }
}

async function loadRelatedData() {
  relatedLoading.value = true;
  try {
    const params: any = { pageSize: 9999 };
    if (objectClass === "PDMAT") {
      params.pdmatId = objectId;
      params.pdmatVersion = objectVersion;
    } else {
      params.pddflId = objectId;
      params.pddflVersion = objectVersion;
    }
    const r = await http.get<any>(relatedViewApi.value, { params });
    if (r.code === 200) {
      relatedList.value = (r.data.items||[]).map(toCamelKeys);
    }
  } catch { relatedList.value = []; }
  finally { relatedLoading.value = false; }
}

async function loadRelatedEditFields() {
  Object.keys(relatedForm).forEach(k => delete relatedForm[k]);
  relatedVersionList.value = [];
  // 加载关联类型字典
  try {
    const adicR = await http.get<any>("/api/ADIC", { params: { pageSize: 100, dicClass: "关联对象类型" } });
    if (adicR.code === 200) relatedTypeList.value = adicR.data.items || [];
  } catch { relatedTypeList.value = []; }
  if (relatedEditId.value) {
    try {
      const r = await http.get<any>(`/api/PDPTD/${relatedEditId.value}`);
      if (r.code === 200) {
        Object.assign(relatedForm, toCamelKeys(r.data||{}));
        // 编辑时加载已有对象的版本列表
        const linkedId = objectClass === "PDMAT" ? relatedForm.pddflId : relatedForm.pdmatId;
        if (linkedId) {
          relatedSelectType.value = objectClass === "PDMAT" ? "pddflId" : "pdmatId";
          await loadRelatedVersions(linkedId);
        }
      }
    } catch { /* ignore */ }
  } else {
    // 新增：根据当前对象类型自动填入
    if (objectClass === "PDMAT") {
      relatedForm.pdmatId = objectId;
      relatedForm.pdmatVersion = objectVersion;
      relatedForm.partDocType = relatedTypeList.value.length > 0 ? relatedTypeList.value[0].dicCode : "PDMAT";
      relatedForm.docName = objectName || objectCode;
    } else {
      relatedForm.pddflId = objectId;
      relatedForm.pddflVersion = objectVersion;
      relatedForm.partDocType = relatedTypeList.value.length > 0 ? relatedTypeList.value[0].dicCode : "PDDFL";
      relatedForm.docName = objectName || objectCode;
    }
    relatedForm.createDate = new Date().toISOString().slice(0,19);
  }
  try {
    const r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "PDPTD" } });
    if (r.code === 200) {
      relatedEditFields.value = (r.data.items||[])
        .filter((c:any) => {
          const cn = camelName(c.columnname||c.columnName||"");
          const isReadonly = c.isreadonly||c.isReadonly||false;
          if (!c.isvisable) return false;
          if (isReadonly) return false;
          if (cn==='id'||cn==='pdmveId'||cn==='pddveId') return false;
          return true;
        })
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({
          ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"",
          isreadonly: c.isreadonly||false, isnotnull: c.isnotnull||c.isNotNull||false
        }));
    }
  } catch { relatedEditFields.value = []; }
  // 确保所有表单字段都有初始值
  relatedEditFields.value.forEach(f => {
    if (!(f.columnname in relatedForm)) relatedForm[f.columnname] = '';
  });
}

// 页面级别只读：当前对象自身的 ID/Version 字段不允许修改
function isRelatedFieldLocked(f: any): boolean {
  const cn = f.columnname || "";
  if (objectClass === "PDMAT") {
    return cn === "pdmatId" || cn === "pdmatVersion";
  } else {
    return cn === "pddflId" || cn === "pddflVersion";
  }
}

// 对象ID字段：显示名称而非纯数字
function relatedIdDisplay(fieldName: string): string {
  const id = relatedForm[fieldName];
  if (id === undefined || id === null || id === "") return "";
  const name = relatedForm.docName || "";
  return name ? `${name}（ID:${id}）` : `ID:${id}`;
}

// 非特殊处理的普通字段（ACLN 通用渲染）
const relatedSpecialFields = new Set(["pdmatId","pddflId","pdmatVersion","pddflVersion","docName","partDocType"]);
const relatedNormalFields = computed(() => new Set(
  relatedEditFields.value.map(f => f.columnname).filter(n => !relatedSpecialFields.has(n))
));

function relatedFieldRules(f:any) {
  if (f.columnname==='id' || f.isreadonly || isRelatedFieldLocked(f)) return [];
  return f.isnotnull ? [{ required: true, message: (f.chname||'')+'不能为空', trigger: 'blur' }] : [];
}

function handleRelatedAdd() {
  relatedEditId.value = 0;
  showRelatedDialog.value = true;
}

function handleRelatedEdit(row: any) {
  relatedEditId.value = row.id;
  showRelatedDialog.value = true;
}

async function handleRelatedDelete(row: any) {
  try {
    await ElMessageBox.confirm(`确定删除此关联对象记录？`, "删除确认", { type: "warning" });
    const r = await http.request<any>("delete", `/api/PDPTD/${row.id}`);
    if (r.code === 200) { ElMessage.success("删除成功"); loadRelatedData(); }
    else ElMessage.error(r.message||"删除失败");
  } catch { /* cancel */ }
}

async function handleRelatedSubmit() {
  const valid = await relatedFormRef.value?.validate().catch(() => false);
  if (!valid) return;
  relatedSubmitting.value = true;
  try {
    const p: any = {};
    for (const k of Object.keys(relatedForm)) {
      p[k[0]?.toUpperCase()+k.slice(1)] = (relatedForm as any)[k];
    }
    const res = relatedEditId.value
      ? await http.request<any>("put", `/api/PDPTD/${relatedEditId.value}`, { data: p })
      : await http.request<any>("post", "/api/PDPTD", { data: p });
    if (res.code === 200) {
      ElMessage.success(relatedEditId.value?"修改成功":"新增成功");
      showRelatedDialog.value = false;
      loadRelatedData();
    } else {
      ElMessage.error(res.message||"保存失败");
    }
  } catch (e:any) { ElMessage.error(e?.message||"请求异常"); }
  finally { relatedSubmitting.value = false; }
}

// ====== 关联对象选择 ======
function openRelatedSelectDialog(fieldName: string) {
  relatedSelectType.value = fieldName as 'pdmatId'|'pddflId';
  showRelatedSelectDialog.value = true;
  relatedSelectPicked.value = null;
  relatedVersionList.value = [];
}

async function loadRelatedSelectList() {
  const selTable = relatedSelectType.value === 'pdmatId' ? 'PDMAT' : 'PDDFL';
  try {
    const [cfgR, listR] = await Promise.all([
      http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: selTable } }),
      http.get<any>(`/api/${selTable}`, { params: { pageSize: 500 } })
    ]);
    if (cfgR.code === 200) {
      relatedSelectColumns.value = (cfgR.data.items||[])
        .filter((c:any) => c.isvisable)
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({ ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"" }));
    }
    if (listR.code === 200) {
      let items = (listR.data.items||[]).map(toCamelKeys);
      // 排除已关联的对象：relatedList 中已有对应 ID 的记录
      const excludeField = relatedSelectType.value === 'pdmatId' ? 'pdmatId' : 'pddflId';
      const existingIds = new Set(relatedList.value.map((r:any) => r[excludeField]).filter(Boolean));
      items = items.filter((x:any) => !existingIds.has(x.id));
      relatedSelectList.value = items;
    }
  } catch { relatedSelectList.value = []; }
}

function onRelatedSelectRow(row: any) {
  relatedSelectPicked.value = row;
}

async function confirmRelatedSelect() {
  if (!relatedSelectPicked.value) return;
  const row = relatedSelectPicked.value;
  const isPart = relatedSelectType.value === 'pdmatId';
  relatedForm[relatedSelectType.value] = row.id;
  relatedForm.docName = isPart ? (row.iName||row.iCode) : (row.fileName||row.fileNo);
  showRelatedSelectDialog.value = false;
  await loadRelatedVersions(row.id);
}

async function loadRelatedVersions(selObjectId: any) {
  try {
    const isPart = relatedSelectType.value === 'pdmatId';
    const verTable = isPart ? 'PDMVE' : 'PDDVE';
    const paramName = isPart ? 'pdmatId' : 'pddflId';
    const versionField = isPart ? 'pdmatVersion' : 'pddflVersion';
    const r = await http.get<any>(`/api/${verTable}`, { params: { pageSize: 999, [paramName]: selObjectId } });
    if (r.code === 200) {
      relatedVersionList.value = (r.data.items||[]).map((v:any) => v.version||v.Version||"").filter(Boolean);
      // 默认选择最新版本（列表最后一条通常是最新）
      if (relatedVersionList.value.length > 0) {
        relatedForm[versionField] = relatedVersionList.value[0]; // 最新版本排最前
      }
    }
  } catch { relatedVersionList.value = []; }
}

// ====== 选择图片（缩略图） ======
const thumbInputRef = ref<HTMLInputElement>();
const showThumbDialog = ref(false);
const thumbUploading = ref(false);
const thumbFile = ref<File | null>(null);
const thumbPreviewUrl = ref("");
const thumbFileName = ref("");

function handleSelectImage() {
  thumbInputRef.value?.click();
}

function onThumbSelected(e: Event) {
  const input = e.target as HTMLInputElement;
  const file = input.files?.[0];
  if (!file) return;
  thumbFile.value = file;
  thumbPreviewUrl.value = URL.createObjectURL(file);
  thumbFileName.value = file.name;
  showThumbDialog.value = true;
  input.value = "";
}

async function doThumbUpload() {
  if (!thumbFile.value) return;
  thumbUploading.value = true;
  try {
    // 1. 上传缩略图到 PDMATH 附件表，获取附件 ID
    const athFd = new FormData();
    athFd.append("file", thumbFile.value);
    athFd.append("athDesc", thumbFileName.value || "缩略图");
    athFd.append("fileName", thumbFileName.value || thumbFile.value.name);
    const athR = await http.request<any>("post", `/api/PDMATH/upload?athClass=${objectClass}&objectId=${objectId}&objectVersion=${encodeURIComponent(objectVersion)}`, {
      data: athFd,
      headers: { "Content-Type": "multipart/form-data" }
    });
    if (athR.code !== 200) { ElMessage.error(athR.message || "上传附件失败"); return; }
    const athId = athR.data?.id;
    // 2. 查询当前版本的版本记录，将附件 ID 写入 ThumbnailId
    const verParam = objectClass === "PDMAT" ? "pdmatId" : "pddflId";
    const verR = await http.get<any>(`/api/${verTable.value}`, {
      params: { [verParam]: objectId, pageSize: 999 }
    });
    if (verR.code === 200 && verR.data?.items?.length > 0) {
      const targetVer = verR.data.items.find((v: any) => (v.version || v.Version) === objectVersion);
      if (targetVer) {
        const verId = targetVer.id;
        await http.request<any>("put", `/api/${verTable.value}/${verId}`, {
          data: { ...targetVer, thumbnailId: athId }
        });
      }
    }
    ElMessage.success("缩略图上传成功");
    showThumbDialog.value = false;
    loadData();
  } catch (e: any) {
    ElMessage.error(e?.message || "上传失败");
  } finally {
    thumbUploading.value = false;
  }
}

// ====== 粘贴截图 ======
async function handlePasteImage() {
  try {
    const clipboardItems = await navigator.clipboard.read();
    for (const item of clipboardItems) {
      for (const type of item.types) {
        if (type.startsWith("image/")) {
          const blob = await item.getType(type);
          const defaultName = (objectName||objectCode||"screenshot") + "-缩略图.png";
          thumbFile.value = new File([blob], defaultName, { type: "image/png" });
          thumbPreviewUrl.value = URL.createObjectURL(thumbFile.value);
          thumbFileName.value = defaultName;
          showThumbDialog.value = true;
          return;
        }
      }
    }
    ElMessage.warning("剪贴板中没有图片数据，请先截图（Win+Shift+S 或 PrintScreen）");
  } catch {
    ElMessage.warning("无法读取剪贴板，请确认已授予剪贴板权限，或使用「选择图片」按钮上传");
  }
}

// ====== 修改属性弹窗 ======
const showEditDialog = ref(false);
const editFormRef = ref<FormInstance>();
const editSubmitting = ref(false);
const editMainFields = ref<any[]>([]);
const editVerFields = ref<any[]>([]);
const editBoolFields = new Set(["isSystem","isDefault","isUse","checkoutStatus","isvisible"]);
const editDateFields = new Set(["createDate","updateDate","createTime","updateTime","releaseDate","versionDate"]);
const editForm = reactive<Record<string,any>>({});
// 文档类型下不可修改的字段（columnname 小写）
// 页面级只读字段（不依赖 ACLN 配置）
const docLockedFields = new Set(["filename","filepath","filecontent","filesize","fileNo","fileName","filePath","fileContent","fileSize","checkoutstatus"]);
const partLockedFields = new Set(["checkoutstatus"]);

function isEditFieldLocked(f: any): boolean {
  const cn = (f.columnname || "").toLowerCase();
  if (objectClass !== "PDMAT") { if (docLockedFields.has(cn)) return true; }
  else { if (partLockedFields.has(cn)) return true; }
  return false;
}

function editFieldRules(f: any) {
  if (isEditFieldLocked(f)) return [];
  return f.isnotnull || f.isNotNull
    ? [{ required: true, message: (f.chname || f.chName || "") + "不能为空", trigger: "blur" }]
    : [];
}

async function loadEditFields() {
  // 初始化表单：主表数据 + 版本表数据（ver_ 前缀）
  Object.keys(editForm).forEach(k => delete editForm[k]);
  Object.assign(editForm, { ...mainInfo.value });
  // 填入版本字段当前值
  for (const k of Object.keys(verInfo.value)) {
    editForm["ver_" + k] = verInfo.value[k];
  }
  try {
    const [mainCfgR, verCfgR] = await Promise.all([
      http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: mainTable.value } }),
      http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: verTable.value } })
    ]);
    // 主表字段：排除不可见、只读、以及系统保留字段
    if (mainCfgR.code === 200) {
      editMainFields.value = (mainCfgR.data.items || [])
        .filter((c: any) => {
          const cn = camelName(c.columnname || c.columnName || "");
          const isVisable = c.isvisable ?? c.isVisable ?? true;
          const isReadonly = c.isreadonly ?? c.isReadonly ?? false;
          if (cn === "id" || cn === "dircode" || cn === "lastversion") return false;
          if (!isVisable || isReadonly) return false;
          return true;
        })
        .sort((a: any, b: any) => (a.displayindex ?? a.displayIndex ?? 0) - (b.displayindex ?? b.displayIndex ?? 0))
        .map((c: any) => ({
          ...c,
          columnname: camelName(c.columnname || c.columnName || ""),
          chname: c.chname || c.chName || "",
          isreadonly: c.isreadonly ?? c.isReadonly ?? false,
          isnotnull: c.isnotnull ?? c.isNotNull ?? false
        }));
    }
    // 版本表字段：排除不可见、只读、以及系统保留字段
    if (verCfgR.code === 200) {
      editVerFields.value = (verCfgR.data.items || [])
        .filter((c: any) => {
          const cn = camelName(c.columnname || c.columnName || "");
          const isVisable = c.isvisable ?? c.isVisable ?? true;
          const isReadonly = c.isreadonly ?? c.isReadonly ?? false;
          if (cn === "id" || cn === "filecontent") return false;
          if (!isVisable || isReadonly) return false;
          return true;
        })
        .sort((a: any, b: any) => (a.displayindex ?? a.displayIndex ?? 0) - (b.displayindex ?? b.displayIndex ?? 0))
        .map((c: any) => ({
          ...c,
          columnname: camelName(c.columnname || c.columnName || ""),
          chname: c.chname || c.chName || "",
          isreadonly: c.isreadonly ?? c.isReadonly ?? false,
          isnotnull: c.isnotnull ?? c.isNotNull ?? false
        }));
    }
  } catch { editMainFields.value = []; editVerFields.value = []; }
  // 确保所有表单字段都有初始值（列表 API 可能不返回某些非核心字段如 remark）
  editMainFields.value.forEach(f => {
    if (!(f.columnname in editForm)) editForm[f.columnname] = mainInfo.value[f.columnname] ?? '';
  });
  editVerFields.value.forEach(f => {
    const key = 'ver_' + f.columnname;
    if (!(key in editForm)) editForm[key] = verInfo.value[f.columnname] ?? '';
  });
}

function openEditDialog() {
  showEditDialog.value = true;
}

async function handleEditSubmit() {
  const valid = await editFormRef.value?.validate().catch(() => false);
  if (!valid) return;
  editSubmitting.value = true;
  try {
    // 主表字段
    const mainPayload: any = {};
    for (const k of Object.keys(editForm)) {
      if (k.startsWith("ver_")) continue; // 版本字段单独处理
      if (docLockedFields.has(k.toLowerCase()) || partLockedFields.has(k.toLowerCase())) continue;
      mainPayload[k[0]?.toUpperCase() + k.slice(1)] = (editForm as any)[k];
    }
    for (const k of Object.keys(mainInfo.value)) {
      const pk = k[0]?.toUpperCase() + k.slice(1);
      if (!(pk in mainPayload)) mainPayload[pk] = mainInfo.value[k];
    }
    // 版本表字段
    const verPayload: any = {};
    for (const k of Object.keys(editForm)) {
      if (!k.startsWith("ver_")) continue;
      const realKey = k.slice(4); // 去掉 ver_ 前缀
      verPayload[realKey[0]?.toUpperCase() + realKey.slice(1)] = (editForm as any)[k];
    }
    for (const k of Object.keys(verInfo.value)) {
      const pk = k[0]?.toUpperCase() + k.slice(1);
      if (!(pk in verPayload)) verPayload[pk] = verInfo.value[k];
    }

    // 提交主表
    const mainRes = await http.request<any>("put", `/api/${mainTable.value}/${objectId}`, { data: mainPayload });
    if (mainRes.code !== 200) { ElMessage.error(mainRes.message || "主表修改失败"); editSubmitting.value = false; return; }

    // 提交版本表（如果存在）
    const verId = verInfo.value.id;
    if (verId) {
      const verRes = await http.request<any>("put", `/api/${verTable.value}/${verId}`, { data: verPayload });
      if (verRes.code !== 200) { ElMessage.error(verRes.message || "版本表修改失败"); editSubmitting.value = false; return; }
    }

    ElMessage.success("修改成功");
    showEditDialog.value = false;
    loadData();
  } catch (e: any) {
    ElMessage.error(e?.message || "请求异常");
  } finally {
    editSubmitting.value = false;
  }
}

// ====== 可视化预览 ======
const showPreview = ref(false);
const previewType = ref<"image"|"pdf"|"office"|"unsupported">("unsupported");
const previewUrl = ref("");
const officePreviewUrl = ref("");

function getFileDownloadUrl(id: number, fileName?: string) {
  const token = getToken()?.accessToken || "";
  const url = `/api/PDMATH/${id}/download?token=${encodeURIComponent(token)}`;
  return url;
}

async function handlePreview() {
  // 从附件表中获取文件列表，选第一个预览
  try {
    const r = await http.get<any>("/api/PDMATH", { params: { athClass: objectClass, objectId } });
    if (r.code !== 200 || (r.data.items||[]).length === 0) {
      ElMessage.warning("该对象暂无附件，无法预览");
      return;
    }
    const firstFile = r.data.items[0];
    const fileName = (firstFile.fileName || "").toLowerCase();
    const dlUrl = getFileDownloadUrl(firstFile.id, firstFile.fileName);
    previewUrl.value = dlUrl;

    // 根据扩展名判断预览类型
    const ext = fileName.split(".").pop() || "";
    const imageExts = ["jpg","jpeg","png","gif","bmp","webp","svg"];
    const officeExts = ["docx","xlsx","pptx","doc","xls","ppt"];
    if (imageExts.includes(ext)) {
      previewType.value = "image";
    } else if (ext === "pdf") {
      previewType.value = "pdf";
    } else if (officeExts.includes(ext)) {
      previewType.value = "office";
      // Microsoft Office Online 预览（需要文件 URL 可公网访问）
      officePreviewUrl.value = `https://view.officeapps.live.com/op/view.aspx?src=${encodeURIComponent(dlUrl)}`;
    } else {
      previewType.value = "unsupported";
    }
    showPreview.value = true;
  } catch {
    ElMessage.warning("获取附件列表失败");
  }
}

function downloadFile() {
  if (previewUrl.value) {
    window.open(previewUrl.value);
  }
}

async function loadVersionColumns() {
  try {
    let r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "pversionview" } });
    if (!r.data?.items?.length) {
      await http.get<any>("/api/PVersionView/table-config");
      r = await http.get<any>("/api/ACLN", { params: { pageSize: 200, tableName: "pversionview" } });
    }
    if (r.code === 200) {
      versionColumns.value = (r.data.items||[])
        .filter((c:any) => c.isvisable)
        .sort((a:any,b:any) => (a.displayindex||0)-(b.displayindex||0))
        .map((c:any) => ({ ...c, columnname: camelName(c.columnname||c.columnName||""), chname: c.chname||c.chName||"" }));
    }
  } catch { versionColumns.value = []; }
}

async function loadVersionData() {
  versionLoading.value = true;
  try {
    const r = await http.get<any>("/api/PVersionView", {
      params: { objectId, objectClass, pageSize: 9999 }
    });
    if (r.code === 200) {
      versionList.value = (r.data.items||[]).map(toCamelKeys);
    }
  } catch { versionList.value = []; }
  finally { versionLoading.value = false; }
}

function handleClose() {
  const tagStore = useMultiTagsStoreHook();
  const tags = tagStore.multiTags;
  const currentRoute = router.currentRoute.value;
  // 找到当前标签的索引并删除
  const idx = tags.findIndex((t: any) => t.path === currentRoute.path);
  if (idx !== -1) {
    tagStore.handleTags("splice", "", { startIndex: idx, length: 1 });
  }
  // 导航到最后一个标签或首页
  const remaining = tags.filter((t: any, i: number) => i !== idx);
  if (remaining.length > 0) {
    const last = remaining[remaining.length - 1];
    router.push({ path: last.path, query: last.query || {} });
  } else {
    router.push("/");
  }
}

function handleVersionDetail(row: any) {
  router.push({
    path: "/product/object-detail",
    query: {
      objectId: row.objectId,
      objectClass: row.objectClass,
      objectVersion: row.version,
      objectName: row.objectName || "",
      objectCode: row.objectCode || ""
    }
  });
}

onMounted(() => {
  loadData();
  loadVersionColumns();
  // query 参数路由标签页框架不会自动创建，需手动 push
  // 路由 name + 标签 name + cachePageList + defineOptions name 必须一致
  const currentRoute = router.currentRoute.value;
  const title = `${(objectClass==='PDMAT'?'零部件':'文档')+'详细：'+(objectName||objectCode)}`;
  currentRoute.meta = { ...currentRoute.meta, title, keepAlive: true };
  handleAliveRoute({ name: "ProductObjectDetail" } as any, "add");
  const tagStore = useMultiTagsStoreHook();
  tagStore.handleTags("push", {
    path: currentRoute.path,
    query: currentRoute.query,
    name: "ProductObjectDetail",
    meta: { title, keepAlive: true }
  });
});

// 标签页重新激活时刷新数据
onActivated(() => {
  loadData();
});

// 切换到关联对象/版本标签时懒加载数据
watch(activeTab, (tab) => {
  if (tab === "related" && relatedList.value.length === 0) {
    loadRelatedData();
  }
  if (tab === "version" && versionList.value.length === 0) {
    loadVersionData();
  }
});
</script>

<style scoped>
.detail-container { padding: 16px; height: calc(100vh - 100px); overflow-y: auto; }
.detail-title-tag { font-size: 17px; font-weight: 600; color: #409eff; }
.mb-4 { margin-bottom: 16px; }
.flex{display:flex}.justify-between{justify-content:space-between}.items-center{align-items:center}
.gap-2{gap:8px}.text-base{font-size:16px}.font-medium{font-weight:500}

.attrs-layout { display: flex; gap: 24px; align-items: flex-start; }
.attrs-image { flex-shrink: 0; width: 250px; }
.image-placeholder { width: 250px; height: 250px; display: flex; flex-direction: column; align-items: center; justify-content: center; background: #f5f7fa; border: 1px dashed #dcdfe6; border-radius: 4px; color: #c0c4cc; }
.image-buttons { display: flex; gap: 8px; margin-top: 10px; justify-content: center; }
.attrs-props { flex: 1; min-width: 0; overflow: hidden; }
.attrs-props :deep(.el-descriptions) { width: 100%; }
.attrs-props :deep(.el-descriptions table) { width: 100%; table-layout: fixed; }
/* 两表标签列等宽（约 30%），值列等宽（约 70%） */
.attrs-props :deep(.el-descriptions__label) { width: 30%; word-break: keep-all; }
.attrs-props :deep(.el-descriptions__content) { width: 70%; }
.props-section { margin-bottom: 16px; }
.props-section:last-child { margin-bottom: 0; }
.props-section-header { display: flex; align-items: center; justify-content: space-between; margin-bottom: 8px; }
.props-section-title { font-size: 14px; font-weight: 600; color: #303133; padding-left: 8px; border-left: 3px solid #409eff; }
.mt-2 { margin-top: 8px; }
.mt-4 { margin-top: 16px; }
.text-gray-400 { color: #9ca3af; }
.text-gray-500 { color: #6b7280; }
.text-sm { font-size: 14px; }
.text-center { text-align: center; }

.preview-container { min-height: 400px; display: flex; align-items: center; justify-content: center; }
.preview-iframe { width: 100%; height: 75vh; border: none; }
.preview-image-wrapper { text-align: center; }
.preview-unsupported { text-align: center; padding: 60px 0; }
.edit-form-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 16px}
</style>
