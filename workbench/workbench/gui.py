"""Standalone SteelStructureSuite DSL inspection workbench; no user-facing CLI."""
from __future__ import annotations

import csv
import hashlib
import json
import re
import sys
import threading
import traceback
from collections import defaultdict
from datetime import datetime
from pathlib import Path

from PySide6.QtCore import Qt, QTimer, QSignalBlocker, Signal
from PySide6.QtGui import QColor, QBrush, QAction, QPixmap
from PySide6.QtWidgets import (
    QApplication, QMainWindow, QWidget, QVBoxLayout, QHBoxLayout, QFormLayout,
    QSplitter, QTreeWidget, QTreeWidgetItem, QLineEdit, QPushButton, QLabel,
    QComboBox, QScrollArea, QTabWidget, QStackedWidget, QPlainTextEdit, QFileDialog,
    QMessageBox, QStatusBar, QProgressBar, QCheckBox, QSlider, QMenu, QSizePolicy,
    QTableWidget, QTableWidgetItem, QHeaderView, QGroupBox, QDialog, QCompleter, QProgressDialog,
)

from . import engine, dsl, assembly_parameters as ap
from .preview_scheduler import PreviewScheduler, parameter_signature
from .viewport import ModelViewport, render_png

ROLE = Qt.ItemDataRole.UserRole
HEADER_COLOR = QColor("#2F6F9F")
LABELS = {
    "span": "跨度 (mm)", "spanmm": "跨度 (mm)",
    "length": "长度 (mm)", "lengthmm": "长度 (mm)",
    "height": "高度 (mm)", "heightmm": "高度 (mm)",
    "subheight": "辅助高度 (mm)", "subheightmm": "辅助高度 (mm)",
    "baycount": "跨数", "columnsection": "柱截面", "beamsection": "梁截面",
    "bracesection": "支撑截面", "pipenominaldia": "管道公称直径 (mm)",
    "platethickness": "板厚 (mm)", "width": "宽度 (mm)", "widthmm": "宽度 (mm)",
    "section": "截面规格", "tiercount": "层数", "racktiercount": "管廊层数",
    "rackbracemode": "管廊支撑", "stairlayout": "楼梯布置", "brace": "支撑形式", "bracemode": "支撑形式",
    "basetype": "柱脚形式", "material": "材质", "rotation": "旋转角 (°)",
    "orientation": "截面方向", "sectionorientation":"截面方向", "sectionalign":"截面对齐",
    "planalign":"平面对齐", "originx":"插入点 X (mm)", "originy":"插入点 Y (mm)",
    "originz":"插入点 Z (mm)", "rotationdeg":"旋转角 (°)", "material":"材质",
    "awidth":"A 单元宽度 (mm)", "bwidth":"B 单元宽度 (mm)", "beamlength":"主梁长度 (mm)", "railsection":"横杆截面", "railcount":"每单元横杆数",
    "platecontourserialized":"钢板精确轮廓 / B90 单折定义",
    "rackbayspacingstext":"管廊跨距列表", "zonebaysxtext":"X 方向跨距列表", "zonebaysytext":"Y 方向跨距列表",
}


def _label(key):
    return LABELS.get(re.sub(r"[^a-z0-9]", "", str(key).casefold()), str(key))


def _json(value):
    # Engine's report is required to be JSON safe. Do not silently discard
    # contracts or convert unsupported engine types to an unrelated string.
    return json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False)


def _safe_name(value):
    return re.sub(r"[^A-Za-z0-9_.-]+", "_", str(value)).strip("._") or "model"


def _validation_status(report):
    """Respect the engine's declared outcome rather than invent a pass."""
    if not isinstance(report, dict):
        return "未知"
    for key in ("passed", "ok", "valid", "is_valid", "pass"):
        if isinstance(report.get(key), bool):
            if report[key] is False:
                return "未通过"
            # Surface geometry/interference warnings separately if present.
            if report.get("warnings") or report.get("interferences"):
                return "通过/有警告"
            return "通过"
    for key in ("failures", "errors"):
        if report.get(key):
            return "未通过"
    status = report.get("status")
    if isinstance(status, str) and status:
        return {"pass":"通过","review":"待复核","error":"未通过","warning":"警告"}.get(status.casefold(),status)
    return "已检查/未分级"


class ParameterEditor(QWidget):
    """Editable native model parameters with round-trip type preservation."""

    parametersChanged = Signal()

    def __init__(self, parent=None):
        super().__init__(parent)
        self._fields = {}
        self._default_values = {}
        self._loading = False
        self.form = QFormLayout(self)
        self.form.setContentsMargins(6, 8, 6, 8)
        self.form.setFieldGrowthPolicy(QFormLayout.FieldGrowthPolicy.AllNonFixedFieldsGrow)
        self.form.setLabelAlignment(Qt.AlignmentFlag.AlignLeft | Qt.AlignmentFlag.AlignVCenter)
        self.form.setVerticalSpacing(5)

    def _emit_changed(self, *_args):
        if not self._loading:
            self.parametersChanged.emit()

    def load(self, params, definitions=None):
        definitions=definitions or {}
        self._loading = True
        try:
            while self.form.rowCount():
                self.form.removeRow(0)
            self._fields.clear()
            self._default_values = dict(params)
            for key, value in params.items():
                if isinstance(value, bool):
                    widget = QCheckBox()
                    widget.setChecked(value)
                    widget.setToolTip(str(key))
                    widget.toggled.connect(self._emit_changed)
                elif str(key).casefold().endswith("section") and callable(getattr(engine,"section_names",None)):
                    widget=QComboBox()
                    widget.setEditable(key not in definitions)
                    widget.setInsertPolicy(QComboBox.InsertPolicy.NoInsert)
                    names=definitions[key]["choices"] if key in definitions else engine.section_names()
                    widget.addItems(list(names))
                    widget.setCurrentText(str(value or ""))
                    completer=widget.completer()
                    if completer:
                        completer.setFilterMode(Qt.MatchFlag.MatchContains)
                        completer.setCaseSensitivity(Qt.CaseSensitivity.CaseInsensitive)
                    widget.setToolTip(str(key))
                    widget.currentTextChanged.connect(self._emit_changed)
                else:
                    if isinstance(value, (dict, list, tuple)) or value is None:
                        text = json.dumps(value, ensure_ascii=False)
                    else:
                        text = str(value)
                    widget = QLineEdit(text)
                    limits=definitions.get(key,{})
                    widget.setToolTip(f"{key}: {limits['min']}~{limits['max']}" if "min" in limits else str(key))
                    widget.setClearButtonEnabled(False)
                    widget.textChanged.connect(self._emit_changed)
                    widget.editingFinished.connect(self._emit_changed)
                label = QLabel(_label(key))
                label.setToolTip(str(key))
                self.form.addRow(label, widget)
                self._fields[key] = widget
        finally:
            self._loading = False

    def values(self):
        result = {}
        for key, widget in self._fields.items():
            old = self._default_values[key]
            try:
                if isinstance(old, bool):
                    value = widget.isChecked()
                elif isinstance(widget,QComboBox):
                    value=widget.currentText().strip()
                else:
                    text = widget.text().strip()
                    if isinstance(old, int):
                        # A decimal-looking value that is genuinely an integer
                        # must still be entered as an integer, not silently rounded.
                        value = int(text)
                    elif isinstance(old, float):
                        import math
                        value = float(text)
                        if not math.isfinite(value):
                            raise ValueError("non-finite")
                    elif isinstance(old, (dict, list, tuple)) or old is None:
                        value = json.loads(text)
                        if isinstance(old, (list, tuple)) and not isinstance(value, list):
                            raise ValueError("expected array")
                        if isinstance(old, dict) and not isinstance(value, dict):
                            raise ValueError("expected object")
                    else:
                        value = text
                result[key] = value
                if isinstance(widget, QLineEdit):
                    widget.setStyleSheet("")
            except (ValueError, TypeError, json.JSONDecodeError) as exc:
                if isinstance(widget, QLineEdit):
                    widget.setFocus()
                raise ValueError(f"参数 {_label(key)} 无效：{exc}") from exc
        return result


class WorkbenchWindow(QMainWindow):
    _autoPreviewCompleted = Signal(int, object, object, bool, str)
    _autoPreviewFailed = Signal(int, str)

    def __init__(self, parent=None):
        super().__init__(parent)
        self.setWindowTitle("SteelStructureSuite · 参数化构件工作台")
        self.resize(1440, 860)
        self.setMinimumSize(950, 620)
        self.types = list(engine.list_types())
        self._by_key = {str(x["key"]): x for x in self.types}
        if len(self._by_key) != len(self.types):
            raise ValueError("Native catalog contains duplicate model keys")
        self.model = None
        self.active_key = None
        self.active_file = None
        self._source_params = None
        self._source_sha256 = None
        self._source_modified = False
        self.dsl_paths = []
        self.dsl_folder = None
        self._dsl_states = {}
        self.report = None
        self._batch_queue = []
        self._batch_rows = []
        self._batch_dir = None
        self._batch_total = 0
        self._batch_cancelled = False
        self._batch_running = False
        self._batch_started = None
        self._building = False
        self._preview_lock = threading.Lock()
        self._preview_scheduler = PreviewScheduler(debounce_ms=220)
        self._preview_timer = QTimer(self)
        self._preview_timer.setSingleShot(True)
        self._preview_timer.timeout.connect(self._pump_auto_preview)
        self._autoPreviewCompleted.connect(self._on_auto_preview_completed)
        self._autoPreviewFailed.connect(self._on_auto_preview_failed)
        self._setup()
        self.parameters.parametersChanged.connect(self._schedule_auto_preview)
        self._populate_tree()
        QTimer.singleShot(0, self._open_initial)

    def _open_initial(self):
        # If a packaged DSL directory is shipped alongside the skill, expose
        # it immediately; otherwise wait for the user's file/directory choice.
        if self.active_key is not None or self.active_file is not None or self.dsl_paths:return
        for base in Path(__file__).resolve().parents[1:4]:
            folder=base/"dsl"
            if folder.is_dir():
                try:
                    if self.open_dsl_folder(folder, select_first=True):
                        return
                except Exception:
                    continue
        self.statusBar().clearMessage()

    def _setup(self):
        splitter = QSplitter(Qt.Orientation.Horizontal)
        splitter.setChildrenCollapsible(False)
        self.setCentralWidget(splitter)
        self.setStatusBar(QStatusBar())

        catalog = QWidget()
        left = QVBoxLayout(catalog)
        left.setContentsMargins(7, 7, 5, 7)
        left.setSpacing(5)
        source_buttons=QHBoxLayout()
        self.open_dsl_button=QPushButton("打开 DSL")
        self.open_dsl_button.clicked.connect(self._choose_dsl)
        self.open_dsl_dir_button=QPushButton("打开目录")
        self.open_dsl_dir_button.clicked.connect(self._choose_dsl_folder)
        source_buttons.addWidget(self.open_dsl_button)
        source_buttons.addWidget(self.open_dsl_dir_button)
        left.addLayout(source_buttons)

        self.source_tabs=QStackedWidget()
        dsl_page=QWidget()
        dsl_box=QVBoxLayout(dsl_page)
        dsl_box.setContentsMargins(2,4,2,2)
        dsl_box.setSpacing(4)
        self.dsl_search=QLineEdit()
        self.dsl_search.setPlaceholderText("搜索 DSL 文件名")
        self.dsl_search.setClearButtonEnabled(True)
        self.dsl_search.textChanged.connect(self._populate_dsl_tree)
        dsl_box.addWidget(self.dsl_search)
        self.dsl_count=QLabel("尚未打开 DSL")
        self.dsl_count.setWordWrap(True)
        dsl_box.addWidget(self.dsl_count)
        self.dsl_tree=QTreeWidget()
        self.dsl_tree.setHeaderLabels(["DSL 文件","状态"])
        self.dsl_tree.setAlternatingRowColors(True)
        self.dsl_tree.setUniformRowHeights(True)
        self.dsl_tree.header().setStretchLastSection(False)
        self.dsl_tree.header().setSectionResizeMode(0,QHeaderView.ResizeMode.Stretch)
        self.dsl_tree.header().setSectionResizeMode(1,QHeaderView.ResizeMode.ResizeToContents)
        self.dsl_tree.currentItemChanged.connect(self._select_dsl_item)
        dsl_box.addWidget(self.dsl_tree,1)
        self.source_tabs.addWidget(dsl_page)

        catalog_page=QWidget()
        catalog_box=QVBoxLayout(catalog_page)
        catalog_box.setContentsMargins(2,4,2,2)
        catalog_box.setSpacing(4)
        self.search=QLineEdit()
        self.search.setPlaceholderText("搜索分类、名称或类型")
        self.search.setClearButtonEnabled(True)
        self.search.textChanged.connect(self._populate_tree)
        catalog_box.addWidget(self.search)
        self.catalog_count=QLabel("")
        catalog_box.addWidget(self.catalog_count)
        self.tree=QTreeWidget()
        self.tree.setHeaderLabels(["原生构件 / 类型","支持"])
        self.tree.setAlternatingRowColors(True)
        self.tree.setUniformRowHeights(True)
        self.tree.header().setStretchLastSection(False)
        self.tree.header().setSectionResizeMode(0,QHeaderView.ResizeMode.Stretch)
        self.tree.header().setSectionResizeMode(1,QHeaderView.ResizeMode.ResizeToContents)
        self.tree.currentItemChanged.connect(self._select_type)
        self.tree.itemDoubleClicked.connect(self._on_catalog_double_click)
        catalog_box.addWidget(self.tree,1)
        self.source_tabs.addWidget(catalog_page)
        left.addWidget(self.source_tabs,1)
        batch_line=QHBoxLayout()
        self.batch_choice=QComboBox()
        self.batch_choice.addItem("全部 DSL 文件","dsl_all")
        self.batch_choice.addItem("当前 DSL 文件","dsl_current")
        self.batch_button=QPushButton("批量检查")
        self.batch_button.clicked.connect(self._begin_batch)
        batch_line.addWidget(self.batch_choice,1)
        batch_line.addWidget(self.batch_button)
        left.addLayout(batch_line)
        splitter.addWidget(catalog)

        middle = QWidget()
        center = QVBoxLayout(middle)
        center.setContentsMargins(2, 7, 2, 7)
        center.setSpacing(4)
        self.model_title = QLabel("打开 DSL 文件以查看真实几何")
        self.model_title.setStyleSheet("font-weight: 600;")
        center.addWidget(self.model_title)
        toolbar = QHBoxLayout()
        toolbar.setSpacing(4)
        self.view_choice = QComboBox()
        for label, mode in (("等轴测", "iso"), ("正视", "front"), ("右视", "side"),
                            ("俯视", "top"), ("四视图", "four")):
            self.view_choice.addItem(label, mode)
        self.view_choice.currentIndexChanged.connect(self._change_view)
        self.view_choice.setToolTip("正交投影，相机自动适配当前构件")
        toolbar.addWidget(self.view_choice)
        fit = QPushButton("适合窗口")
        fit.clicked.connect(lambda: self.viewport.fit())
        toolbar.addWidget(fit)
        self.edge_toggle = QCheckBox("特征边线"); self.edge_toggle.setChecked(True)
        self.edge_toggle.toggled.connect(lambda checked: self.viewport.set_edges(checked))
        self.edge_toggle.setToolTip("显示真实三角网格的边，并非 CAD 隐线消除")
        toolbar.addWidget(self.edge_toggle)
        self.explode_label = QLabel("分解")
        toolbar.addWidget(self.explode_label)
        self.explode = QSlider(Qt.Orientation.Horizontal)
        self.explode.setRange(0, 100)
        self.explode.setFixedWidth(80)
        self.explode.valueChanged.connect(lambda value: self.viewport.set_explode(value))
        self.explode.setToolTip("仅预览显示的分解装配图，不修改几何和参数")
        toolbar.addWidget(self.explode)
        toolbar.addStretch(1)
        self.save_png = QPushButton("保存四视图")
        self.save_png.clicked.connect(self._save_png)
        toolbar.addWidget(self.save_png)
        center.addLayout(toolbar)
        self.viewport = ModelViewport()
        self.viewport.part_selected.connect(self._part_selected_in_view)
        self.viewport.render_error.connect(lambda message: self.statusBar().showMessage("视口渲染失败：" + message))
        self.viewport.setSizePolicy(QSizePolicy.Policy.Expanding, QSizePolicy.Policy.Expanding)
        center.addWidget(self.viewport, 1)
        self.model_info = QLabel("")
        self.model_info.setToolTip("Z 向上 · mm · 拖动旋转 / 中键平移 / 滚轮缩放；离线模型不代替 CAD 真机与工程审查。")
        below = QHBoxLayout()
        below.addWidget(self.model_info, 1)
        self.clip_axis = QComboBox()
        for title, axis in (("无剖切", ""), ("X 剖切", "x"), ("Y 剖切", "y"), ("Z 剖切", "z")):
            self.clip_axis.addItem(title, axis)
        self.clip_axis.currentIndexChanged.connect(self._update_clip)
        self.clip_axis.setToolTip("仅预览视口半空间剖切，不生成真实剖切面或修改零件")
        below.addWidget(self.clip_axis)
        self.clip_position = QSlider(Qt.Orientation.Horizontal)
        self.clip_position.setRange(0, 100)
        self.clip_position.setValue(50)
        self.clip_position.setFixedWidth(90)
        self.clip_position.setEnabled(False)
        self.clip_position.valueChanged.connect(self._update_clip)
        below.addWidget(self.clip_position)
        center.addLayout(below)
        splitter.addWidget(middle)

        right = QWidget()
        details = QVBoxLayout(right)
        details.setContentsMargins(5, 7, 7, 7)
        details.setSpacing(5)
        self.tabs = QTabWidget()
        details.addWidget(self.tabs, 1)

        params_page = QWidget()
        params_layout = QVBoxLayout(params_page)
        params_layout.setContentsMargins(5, 5, 5, 5)
        self.param_title = QLabel("参数")
        self.param_title.setWordWrap(True)
        params_layout.addWidget(self.param_title)
        scroll = QScrollArea()
        scroll.setWidgetResizable(True)
        self.parameters = ParameterEditor()
        scroll.setWidget(self.parameters)
        params_layout.addWidget(scroll, 1)
        pbuttons = QHBoxLayout()
        self.reset = QPushButton("恢复默认")
        self.reset.clicked.connect(self._reset_params)
        self.rebuild = QPushButton("重新建模")
        self.rebuild.clicked.connect(self._build_active)
        pbuttons.addWidget(self.reset)
        pbuttons.addWidget(self.rebuild, 1)
        params_layout.addLayout(pbuttons)
        self.tabs.addTab(params_page, "参数")

        parts_page = QWidget()
        parts_layout = QVBoxLayout(parts_page)
        parts_layout.setContentsMargins(4, 5, 4, 5)
        self.parts = QTreeWidget()
        self.parts.setHeaderLabels(["零件", "工程角色", "截面"])
        self.parts.setAlternatingRowColors(True)
        self.parts.header().setSectionResizeMode(QHeaderView.ResizeMode.ResizeToContents)
        self.parts.header().setStretchLastSection(True)
        self.parts.itemChanged.connect(self._part_visibility_changed)
        self.parts.currentItemChanged.connect(self._part_changed)
        parts_layout.addWidget(self.parts, 1)
        buttons = QHBoxLayout()
        all_button = QPushButton("全部显示")
        all_button.clicked.connect(self._show_all)
        isolate = QPushButton("单独显示")
        isolate.clicked.connect(self._isolate)
        buttons.addWidget(all_button)
        buttons.addWidget(isolate)
        parts_layout.addLayout(buttons)
        self.tabs.addTab(parts_page, "零件")

        report_page = QWidget()
        report_layout = QVBoxLayout(report_page)
        report_layout.setContentsMargins(4, 5, 4, 5)
        self.report_status = QLabel("尚未建模")
        self.report_status.setWordWrap(True)
        report_layout.addWidget(self.report_status)
        self.report_text = QPlainTextEdit()
        self.report_text.setReadOnly(True)
        self.report_text.setLineWrapMode(QPlainTextEdit.LineWrapMode.NoWrap)
        report_layout.addWidget(self.report_text, 1)
        save_report = QPushButton("保存检查报告")
        save_report.clicked.connect(self._save_report)
        report_layout.addWidget(save_report)
        self.tabs.addTab(report_page, "检查")

        batch_page = QWidget()
        batch_layout = QVBoxLayout(batch_page)
        batch_layout.setContentsMargins(4, 4, 4, 4)
        self.batch_label = QLabel("无批量结果")
        self.batch_label.setWordWrap(True)
        batch_layout.addWidget(self.batch_label)
        self.batch_progress = QProgressBar()
        self.batch_progress.setRange(0, 100)
        self.batch_progress.setValue(0)
        batch_layout.addWidget(self.batch_progress)
        self.cancel_batch = QPushButton("取消剩余构件")
        self.cancel_batch.setEnabled(False)
        self.cancel_batch.clicked.connect(self._cancel_batch)
        batch_layout.addWidget(self.cancel_batch)
        self.batch_table = QTableWidget(0, 3)
        self.batch_table.setHorizontalHeaderLabels(["构件", "检查状态", "零件数"])
        self.batch_table.horizontalHeader().setSectionResizeMode(0, QHeaderView.ResizeMode.Stretch)
        self.batch_table.horizontalHeader().setSectionResizeMode(1, QHeaderView.ResizeMode.ResizeToContents)
        self.batch_table.horizontalHeader().setSectionResizeMode(2, QHeaderView.ResizeMode.ResizeToContents)
        self.batch_table.setSelectionBehavior(QTableWidget.SelectionBehavior.SelectRows)
        self.batch_table.setEditTriggers(QTableWidget.EditTrigger.NoEditTriggers)
        self.batch_table.cellDoubleClicked.connect(self._load_batch_model)
        self.batch_table.currentCellChanged.connect(self._preview_batch_image)
        batch_layout.addWidget(self.batch_table, 1)
        self.batch_image = QLabel("选择一行查看真实四视图；双击重新打开 3D。")
        self.batch_image.setAlignment(Qt.AlignmentFlag.AlignCenter)
        self.batch_image.setWordWrap(True)
        self.batch_image.setMinimumHeight(155)
        self.batch_image.setMaximumHeight(225)
        batch_layout.addWidget(self.batch_image)
        gallery_button = QPushButton("查看四视图大图")
        gallery_button.clicked.connect(self._open_gallery)
        batch_layout.addWidget(gallery_button)
        self.tabs.addTab(batch_page, "批量")

        splitter.addWidget(right)
        splitter.setStretchFactor(0, 0)
        splitter.setStretchFactor(1, 1)
        splitter.setStretchFactor(2, 0)
        splitter.setSizes([300, 790, 345])

        file_menu = self.menuBar().addMenu("文件")
        self.open_dsl_action=QAction("打开 DSL 文件…",self)
        self.open_dsl_action.triggered.connect(self._choose_dsl)
        file_menu.addAction(self.open_dsl_action)
        self.open_dsl_dir_action=QAction("打开 DSL 目录…",self)
        self.open_dsl_dir_action.triggered.connect(self._choose_dsl_folder)
        file_menu.addAction(self.open_dsl_dir_action)
        if callable(getattr(dsl,"save_copy",None)):
            self.save_dsl_action=QAction("另存修改后的 DSL 副本…",self)
            self.save_dsl_action.triggered.connect(self._save_dsl_copy)
            file_menu.addAction(self.save_dsl_action)
        file_menu.addSeparator()
        self.export_png_action = QAction("导出四视图 PNG", self)
        self.export_png_action.triggered.connect(self._save_png)
        file_menu.addAction(self.export_png_action)
        if callable(getattr(engine, "export_glb", None)):
            self.glb_action = QAction("导出 GLB", self)
            self.glb_action.triggered.connect(self._export_glb)
            file_menu.addAction(self.glb_action)
        self.open_results = QAction("打开批量结果", self)
        self.open_results.triggered.connect(self._open_results)
        file_menu.addAction(self.open_results)
        file_menu.addSeparator()
        action = QAction("退出", self)
        action.triggered.connect(self.close)
        file_menu.addAction(action)
        view_menu = self.menuBar().addMenu("视图")
        self.dsl_view_action = QAction("DSL 文件", self)
        self.dsl_view_action.triggered.connect(lambda: self.source_tabs.setCurrentIndex(0))
        view_menu.addAction(self.dsl_view_action)
        self.catalog_view_action = QAction("原生构件索引", self)
        self.catalog_view_action.triggered.connect(lambda: self.source_tabs.setCurrentIndex(1))
        view_menu.addAction(self.catalog_view_action)
        view_menu.addSeparator()
        self.advanced_view_action = QAction("高级视图工具", self)
        self.advanced_view_action.setCheckable(True)
        self.advanced_view_action.toggled.connect(self._set_advanced_view)
        view_menu.addAction(self.advanced_view_action)
        self._set_advanced_view(False)
        self._set_controls(False)
        self.statusBar().clearMessage()

    def _set_advanced_view(self, enabled):
        if not enabled:
            self.edge_toggle.setChecked(True)
            self.explode.setValue(0)
            self.clip_axis.setCurrentIndex(0)
        for widget in (self.edge_toggle, self.explode_label, self.explode,
                       self.clip_axis, self.clip_position):
            widget.setVisible(bool(enabled))

    def _set_controls(self, model_ready):
        self.save_png.setEnabled(bool(model_ready))
        self.export_png_action.setEnabled(bool(model_ready))
        if hasattr(self, "glb_action"):
            self.glb_action.setEnabled(bool(model_ready))
        supported = bool(self.active_key and (
            self._source_params is not None if self.active_file is not None
            else self._by_key.get(self.active_key, {}).get("supported")
        ))
        self.reset.setText("恢复原参数" if self.active_file is not None else "恢复默认")
        editable = supported and self.active_key != dsl.ASSEMBLY_KEY
        self.reset.setVisible(editable)
        self.reset.setEnabled(editable and not self._batch_running)
        self.rebuild.setText("应用参数" if editable else "重新检查")
        self.rebuild.setEnabled(supported and not self._batch_running)
        self.batch_button.setEnabled(bool(self.dsl_paths or self.active_file) and not self._batch_running)
        self.open_results.setEnabled(not self._batch_running)
        for widget in (self.open_dsl_button,self.open_dsl_dir_button,self.open_dsl_action,self.open_dsl_dir_action):
            widget.setEnabled(not self._batch_running)
        if hasattr(self,"save_dsl_action"):
            self.save_dsl_action.setEnabled(bool(self.active_file and model_ready) and self.active_key!=dsl.ASSEMBLY_KEY and not self._batch_running)

    def _choose_dsl(self):
        filename,_=QFileDialog.getOpenFileName(self,"打开 SteelStructureSuite DSL",str(self.dsl_folder or ""),"DSL (*.dsl.json *.json)")
        if filename:
            self.open_dsl(filename)

    def _choose_dsl_folder(self):
        folder=QFileDialog.getExistingDirectory(self,"打开 DSL 目录",str(self.dsl_folder or ""))
        if folder:
            try:
                files=self.open_dsl_folder(folder)
                if not files:QMessageBox.information(self,"DSL 目录","目录中没有可识别的 DSL 文件。")
            except Exception as exc:
                QMessageBox.warning(self,"打开目录失败",str(exc))

    def open_dsl_folder(self,folder,select_first=True):
        if self._batch_running:raise RuntimeError("批量任务进行中")
        folder=Path(folder).expanduser().resolve()
        if not folder.is_dir():raise ValueError(f"不是有效目录：{folder}")
        files=sorted({Path(p).resolve() for p in dsl.list_folder(folder)},key=lambda p:str(p).casefold())
        # Only read files genuinely contained in the user-selected directory.
        files=[p for p in files if p.is_file() and p.is_relative_to(folder)]
        self.dsl_folder=folder
        self.dsl_paths=files
        self._dsl_states={p:"待检查" for p in files}
        self.dsl_search.clear()
        self.source_tabs.setCurrentIndex(0)
        self._populate_dsl_tree()
        self._set_controls(self.model is not None)
        if select_first and files:self.open_dsl(files[0])
        return files

    def _dsl_display_name(self,path):
        return str(path.relative_to(self.dsl_folder)) if self.dsl_folder and path.is_relative_to(self.dsl_folder) else path.name

    def _populate_dsl_tree(self):
        term=self.dsl_search.text().strip().casefold()
        matching=0
        with QSignalBlocker(self.dsl_tree):
            self.dsl_tree.clear()
            selected=None
            folders={}
            for path in self.dsl_paths:
                rel_text=self._dsl_display_name(path)
                if term and term not in rel_text.casefold():continue
                matching+=1
                rel=Path(rel_text)
                parts=rel.parts
                parent=None
                folder_key=()
                for part in parts[:-1]:
                    folder_key=folder_key+(part,)
                    if folder_key not in folders:
                        folder_item=QTreeWidgetItem([part,""])
                        folder_item.setToolTip(0,str(self.dsl_folder.joinpath(*folder_key)) if self.dsl_folder else part)
                        if parent is None:self.dsl_tree.addTopLevelItem(folder_item)
                        else:parent.addChild(folder_item)
                        folders[folder_key]=folder_item
                    parent=folders[folder_key]
                item=QTreeWidgetItem([parts[-1],self._dsl_states.get(path,"待检查")])
                item.setData(0,ROLE,str(path))
                item.setToolTip(0,str(path))
                if parent is None:self.dsl_tree.addTopLevelItem(item)
                else:parent.addChild(item)
                if path==self.active_file:selected=item
            self.dsl_tree.expandAll()
            if selected:
                self.dsl_tree.setCurrentItem(selected)
                self.dsl_tree.scrollToItem(selected)
        self.dsl_count.setText(f"{matching}/{len(self.dsl_paths)} 个 DSL 文件")
        self.dsl_count.setToolTip(str(self.dsl_folder or ""))

    def _select_dsl_item(self,item,previous):
        if self._batch_running or item is None:return
        source=item.data(0,ROLE)
        if source and Path(source)!=self.active_file:
            self.open_dsl(source)

    def open_dsl(self,filename,register=True):
        """Open the specific on-disk DSL, parse strictly, and preview its own
        geometry rather than silently replacing it by a catalog default."""
        if self._batch_running or self._building:return
        self._cancel_auto_preview()
        path=Path(filename).expanduser().resolve()
        if register and path not in self.dsl_paths:
            self.dsl_paths.append(path)
            self.dsl_paths.sort(key=lambda p:str(p).casefold())
        self.active_file=path
        self.active_key=None
        self._source_params=None
        self._source_sha256=None
        self._source_modified=False
        self.source_tabs.setCurrentIndex(0)
        self._clear_model()
        self.parameters.load({})
        self.model_title.setText(path.name)
        self.model_title.setToolTip(str(path))
        self.param_title.setText("DSL 检查中…")
        self.dsl_search.clear()
        self._populate_dsl_tree()
        self._set_controls(False)
        progress=self._make_progress_dialog("正在读取 DSL…")
        update=self._progress_updater(progress,"打开 DSL")
        prior_building=self._building
        self._building=True
        progress.show()
        QApplication.processEvents()
        QApplication.setOverrideCursor(Qt.CursorShape.WaitCursor)
        try:
            update("正在读取 DSL 文件…",0,0)
            try:
                raw_bytes=path.read_bytes()
            except Exception as exc:
                raise ValueError(f"无法读取 DSL 文件：{exc}")
            self._source_sha256=hashlib.sha256(raw_bytes).hexdigest()
            update("正在执行共享 DSL 严格预检…",0,0)
            dsl.precheck_file(path,progress=update)
            update("正在解析 DSL 语义…",0,0)
            key,params=dsl.load(path,precheck=False)
            self.active_key=str(key)
            self._source_params=dict(params)
            info=self._by_key.get(self.active_key,{})
            self.model_title.setText(path.name.removesuffix(".json").removesuffix(".dsl"))
            self.model_title.setToolTip(f"{path}\n{info.get('name',key)}")
            self.param_title.setText("整体参数" if key==dsl.PARAMETRIC_ASSEMBLY_KEY else "只读模型" if key==dsl.ASSEMBLY_KEY else "原始参数")
            self.param_title.setToolTip("参数修改仅用于预览；原文件不变。多构件只读模型请编辑 DSL 的 structures。")
            self.parameters.load(dict(params),self._assembly_parameter_definitions())
            # The CAD DSL executor can route an extended structure differently
            # from the ordinary interactive native placement path. Only the
            # DSL-specific builder may decide whether the source is supported.
            update("正在构建三维几何…",0,0)
            model=self._build_dsl_with_progress(path,progress=update)
            report=getattr(model,"assembly_inspection",None) or engine.inspect_model(model,overlap_tol=.001,progress=update)
            if hashlib.sha256(path.read_bytes()).hexdigest()!=self._source_sha256:
                raise ValueError("DSL 文件在读取或建模期间发生变化，请重新打开。")
            update("正在更新预览视图…",0,0)
            self._apply_model(model,report)
            self._preview_scheduler.mark_applied(parameter_signature(self.active_key, self.active_file, dict(params)), model)
            self.tabs.setCurrentIndex(0)
            self._dsl_states[path]=_validation_status(report)
        except InterruptedError as exc:
            self._dsl_states[path]="待检查"
            self.statusBar().showMessage(str(exc) or "已取消打开 DSL，原文件未改变。")
        except NotImplementedError as exc:
            self._dsl_states[path]="待实现"
            self._show_failure(exc)
            self.report_status.setText("DSL 原生几何待实现，未生成替代外形")
        except Exception as exc:
            self._dsl_states[path]="失败"
            self._show_failure(exc)
        finally:
            progress.close()
            self._building=prior_building
            QApplication.restoreOverrideCursor()
            self._populate_dsl_tree()
            self._set_controls(self.model is not None)

    def _save_dsl_copy(self):
        if self.active_file is None or self.active_key==dsl.ASSEMBLY_KEY or not callable(getattr(dsl,"save_copy",None)):
            return
        target,_=QFileDialog.getSaveFileName(self,"另存修改后的 DSL 副本",str(self.active_file.with_name(self.active_file.name.removesuffix(".json").removesuffix(".dsl")+".edited.dsl.json")),"DSL (*.dsl.json *.json)")
        if target:
            destination=Path(target).expanduser().resolve()
            if destination==self.active_file:
                QMessageBox.warning(self,"另存失败","不可覆盖原 DSL 文件，请使用不同名称。")
                return
            try:
                if hashlib.sha256(self.active_file.read_bytes()).hexdigest()!=self._source_sha256:
                    raise ValueError("原 DSL 文件已被修改，请重新打开。")
                dsl.save_copy(self.active_file,self.parameters.values(),destination)
                self.statusBar().showMessage(f"已另存副本：{destination}；仍需原生工程门禁及真机验证")
            except Exception as exc:QMessageBox.warning(self,"另存失败",str(exc))

    def _populate_tree(self):
        current = self.active_key
        term = self.search.text().casefold().strip()
        groups = defaultdict(list)
        for info in self.types:
            key = str(info["key"])
            name = str(info.get("name") or key)
            category = str(info.get("category") or "其他")
            if term and term not in " ".join((key, name, category)).casefold():
                continue
            groups[category].append(info)
        matching = sum(len(x) for x in groups.values())
        supported = sum(bool(i.get("supported")) for g in groups.values() for i in g)
        self.catalog_count.setText(f"{matching} 个构件 · {supported} 个已支持")
        blocker = QSignalBlocker(self.tree)
        self.tree.clear()
        target_item = None
        first = None
        for category, entries in groups.items():
            root = QTreeWidgetItem([f"{category} ({len(entries)})"])
            root.setData(0, ROLE+1, category)
            self.tree.addTopLevelItem(root)
            for info in entries:
                key = str(info["key"])
                name = str(info.get("name") or key)
                support = bool(info.get("supported"))
                item = QTreeWidgetItem(root, [name, "可预览" if support else "待实现"])
                item.setData(0, ROLE, key)
                item.setToolTip(0, key)
                if not support:
                    item.setForeground(0, QBrush(QColor("#737373")))
                    item.setForeground(1, QBrush(QColor("#737373")))
                if current == key:
                    target_item = item
                elif support and first is None:
                    first = item
            root.setExpanded(bool(term) or len(groups) <= 10)
        if target_item:
            self.tree.setCurrentItem(target_item)
        del blocker

    def _on_catalog_double_click(self, item, col):
        if item and item.data(0, ROLE) is not None and not self._batch_running:
            self._build_active()

    def _select_type(self, item, previous):
        if self._batch_running or item is None:
            return
        key = item.data(0, ROLE)
        if key is None or (str(key) == self.active_key and self.active_file is None):
            return
        key=str(key)
        # Prefer the actual DSL corresponding to the native index whenever
        # the opened directory includes it. This keeps file-based inspection
        # the normal workflow, rather than substituting default geometry.
        match=next((p for p in self.dsl_paths
                    if p.name.removesuffix(".json").removesuffix(".dsl").casefold()==key.casefold()
                    or p.name.removesuffix(".json").removesuffix(".dsl").casefold().endswith("_"+key.casefold())),None)
        if match is not None:
            self.open_dsl(match)
            return
        self._show_type(key, build_now=True)

    def _focus_catalog_type(self,key):
        def find():
            for i in range(self.tree.topLevelItemCount()):
                root=self.tree.topLevelItem(i)
                for j in range(root.childCount()):
                    child=root.child(j)
                    if str(child.data(0,ROLE))==str(key):
                        return root,child
            return None
        match=find()
        if match is None and self.search.text():
            self.search.clear()
            match=find()
        if match is not None:
            root,item=match
            with QSignalBlocker(self.tree):
                root.setExpanded(True)
                self.tree.setCurrentItem(item)
                self.tree.scrollToItem(item)

    def _show_type(self, key, build_now=True):
        self._cancel_auto_preview()
        info = self._by_key[key]
        self.active_key = key
        self.active_file=None
        self._source_params=None
        self._source_sha256=None
        self._source_modified=False
        self.source_tabs.setCurrentIndex(1)
        self._focus_catalog_type(key)
        self._clear_model()
        title = str(info.get("name") or key)
        self.model_title.setText(title)
        self.model_title.setToolTip(f"原生索引 · {key}（非 DSL 检查）")
        if not info.get("supported"):
            self.parameters.load({})
            self.param_title.setText("离线几何待实现")
            self.param_title.setToolTip("该原生类型尚未实现离线几何，禁止用近似外形代替。")
            self.report_status.setText("待实现")
            self.report_text.setPlainText("该类型保留了原生类型索引，Manifold 实体复刻尚未完成。")
            self._set_controls(False)
            self.model_info.setText("待实现 · 未生成模型")
            self.statusBar().clearMessage()
            return
        try:
            self.parameters.load(dict(engine.defaults(key)))
            self.param_title.setText("原生参数（mm）")
            self._set_controls(False)
            if build_now:
                self._build_active()
        except Exception as exc:
            self._show_failure(exc)
            self._set_controls(False)

    def _clear_model(self):
        self.model = None
        self.report = None
        with QSignalBlocker(self.parts):
            self.parts.clear()
        self.report_status.setText("尚未建模")
        self.report_text.clear()
        self.viewport.clear()
        with QSignalBlocker(self.explode):
            self.explode.setValue(0)
        with QSignalBlocker(self.clip_axis):
            self.clip_axis.setCurrentIndex(0)
        with QSignalBlocker(self.clip_position):
            self.clip_position.setValue(50)
            self.clip_position.setEnabled(False)
        self.model_info.clear()
        self.statusBar().clearMessage()

    def _show_failure(self, exc):
        self.report_status.setText("建模或检查失败")
        self.report_text.setPlainText(str(exc))
        self.statusBar().clearMessage()
        self.tabs.setCurrentIndex(2)

    def _assembly_parameter_definitions(self):
        if self.active_key!=dsl.PARAMETRIC_ASSEMBLY_KEY or self.active_file is None:return {}
        from . import assembly_parameters as ap
        return {p["name"]:p for p in ap._parse(ap.sidecar_path(self.active_file).read_text(encoding="utf-8"))["parameters"]}

    def _reset_params(self):
        if self.active_key and not self._batch_running:
            if self.active_file is not None and self._source_params is not None:
                self.parameters.load(dict(self._source_params),self._assembly_parameter_definitions())
            else:
                self.parameters.load(dict(engine.defaults(self.active_key)))
            self._build_active()

    def _make_progress_dialog(self,label,auto_delay_ms=0):
        dlg=QProgressDialog(label,"取消",0,0,self)
        dlg.setWindowModality(Qt.WindowModality.ApplicationModal)
        dlg.setMinimumDuration(auto_delay_ms);dlg.setAutoReset(False);dlg.setAutoClose(False)
        return dlg

    def _progress_updater(self,dialog,cancel_message):
        last=[None]
        def update(phase,done,total):
            if last[0]!=phase:
                dialog.setRange(0,total or 0);last[0]=phase
            dialog.setLabelText(f"{phase} {done}/{total}" if total else (f"{phase} · 已检查 {done} 对" if done else phase))
            if total:dialog.setValue(min(done,total))
            QApplication.processEvents()
            if dialog.wasCanceled():raise InterruptedError(f"已取消{cancel_message}，源 DSL 未改变。")
        return update

    def _build_dsl_with_progress(self,path,values=None,progress=None):
        # Always drive the existing loading/progress dialog for builds so large
        # assemblies never freeze the window; callers may share one dialog.
        if progress is not None:
            return dsl.build_file(path,values,progress=progress)
        dialog=self._make_progress_dialog("准备整体建模…",200)
        update=self._progress_updater(dialog,"整体模型生成")
        prior_building=self._building;self._building=True
        try:return dsl.build_file(path,values,progress=update)
        finally:dialog.close();self._building=prior_building

    def _cancel_auto_preview(self):
        self._preview_timer.stop()
        self._preview_scheduler.cancel_pending()

    def _schedule_auto_preview(self):
        if self._building or self._batch_running or not self.active_key:
            return
        if self.active_file is None and not self._by_key[self.active_key].get("supported"):
            return
        if self.active_file is not None and self._source_params is None:
            return
        try:
            values = self.parameters.values()
        except ValueError as exc:
            self._cancel_auto_preview()
            self.report_status.setText("参数待修正（已保留上次模型）")
            self.statusBar().showMessage(str(exc))
            return

        sig = parameter_signature(self.active_key, self.active_file, values)
        payload = {
            "active_key": self.active_key,
            "active_file": self.active_file,
            "source_sha256": self._source_sha256,
            "source_params": dict(self._source_params) if self._source_params is not None else None,
            "values": dict(values),
        }
        self._preview_scheduler.request(payload, sig, immediate=False)
        self._pump_auto_preview()

    def _pump_auto_preview(self):
        if self._building or self._batch_running:
            return
        work = self._preview_scheduler.take_due()
        if work is not None:
            self._preview_timer.stop()
            t = threading.Thread(target=self._run_auto_preview_worker, args=(work,), daemon=True)
            t.start()
            return
        delay = self._preview_scheduler.next_delay_ms()
        if delay is not None:
            self._preview_timer.start(max(10, delay))

    def _run_auto_preview_worker(self, work):
        try:
            with self._preview_lock:
                p = work.payload
                active_key = p["active_key"]
                active_file = p["active_file"]
                source_sha256 = p["source_sha256"]
                source_params = p["source_params"]
                values = p["values"]
                source_modified = bool(active_file is not None and values != source_params)
                if active_file is not None and not source_modified:
                    current_sha = hashlib.sha256(active_file.read_bytes()).hexdigest()
                    if current_sha != source_sha256:
                        raise ValueError("原 DSL 文件已被外部修改，请重新打开后检查。")
                    model = dsl.build_file(active_file, progress=None)
                elif active_file is not None and active_key == dsl.PARAMETRIC_ASSEMBLY_KEY:
                    if hashlib.sha256(active_file.read_bytes()).hexdigest() != source_sha256:
                        raise ValueError("原 DSL 文件已被外部修改，请重新打开。")
                    model = dsl.build_file(active_file, values, progress=None)
                elif active_file is not None:
                    model = dsl.build_preview(active_key, values)
                else:
                    model = engine.build(active_key, values)
                report = getattr(model, "assembly_inspection", None) or engine.inspect_model(model, overlap_tol=.001)
            self._autoPreviewCompleted.emit(work.version, model, report, source_modified, work.signature)
        except Exception as exc:
            self._autoPreviewFailed.emit(work.version, str(exc))

    def _on_auto_preview_completed(self, version, model, report, source_modified, signature):
        if self._preview_scheduler.complete(version, model):
            if not self._batch_running and not self._building:
                self._source_modified = source_modified
                self._apply_model(model, report, preserve_view=True)
                if self._source_modified:
                    self.report_status.setText("参数修改预览 · " + self.report_status.text())
                    self.model_info.setText(self.model_info.text() + " · 参数预览")
                    self.model_info.setToolTip("仅预览修改后参数，原 DSL 保持不变；批量检查仍使用原文件。")
        self._pump_auto_preview()

    def _on_auto_preview_failed(self, version, error_text):
        if self._preview_scheduler.fail(version, RuntimeError(error_text)):
            if not self._batch_running and not self._building:
                self.report_status.setText("参数预览失败（已保留上次模型）")
                self.report_text.setPlainText(error_text)
                self.statusBar().showMessage(f"参数预览失败：{error_text}")
        self._pump_auto_preview()

    def _build_active(self):
        if self._building or self._batch_running or not self.active_key:
            return
        self._cancel_auto_preview()
        if self.active_file is None and not self._by_key[self.active_key].get("supported"):
            return
        if self.active_file is not None and self._source_params is None:
            return
        self._building = True
        self.rebuild.setEnabled(False)
        QApplication.setOverrideCursor(Qt.CursorShape.WaitCursor)
        try:
            values = self.parameters.values()
            self._source_modified=bool(self.active_file is not None and values!=self._source_params)
            if self.active_file is not None and not self._source_modified:
                current_sha=hashlib.sha256(self.active_file.read_bytes()).hexdigest()
                if current_sha!=self._source_sha256:
                    raise ValueError("原 DSL 文件已被外部修改，请重新打开后检查。")
                model=self._build_dsl_with_progress(self.active_file)
            elif self.active_file is not None and self.active_key == dsl.PARAMETRIC_ASSEMBLY_KEY:
                if hashlib.sha256(self.active_file.read_bytes()).hexdigest()!=self._source_sha256:raise ValueError('原 DSL 文件已被外部修改，请重新打开。')
                model=self._build_dsl_with_progress(self.active_file,values)
            elif self.active_file is not None:
                model=dsl.build_preview(self.active_key,values)
            else:
                model = engine.build(self.active_key, values)
            report = getattr(model,"assembly_inspection",None) or engine.inspect_model(model,overlap_tol=.001)
            self._apply_model(model, report)
            self._preview_scheduler.mark_applied(parameter_signature(self.active_key, self.active_file, values), model)
            if self._source_modified:
                self.report_status.setText("参数修改预览 · "+self.report_status.text())
                self.model_info.setText(self.model_info.text()+" · 参数预览")
                self.model_info.setToolTip("仅预览修改后参数，原 DSL 保持不变；批量检查仍使用原文件。")
        except InterruptedError as exc:
            self.statusBar().showMessage(str(exc)+" 当前仍为上次成功预览。")
        except Exception as exc:
            self._clear_model()
            self._show_failure(exc)
        finally:
            self._building = False
            QApplication.restoreOverrideCursor()
            self._set_controls(self.model is not None)

    def _apply_model(self, model, report, preserve_view=False):
        report_json = _json(report)
        prev_selected = None
        if preserve_view:
            cur_item = self.parts.currentItem()
            if cur_item is not None:
                prev_selected = cur_item.data(0, ROLE)
        self.viewport.set_model(model, preserve_view=preserve_view)
        self.model = model
        self.report = report
        self._set_controls(True)
        if not preserve_view:
            with QSignalBlocker(self.explode):
                self.explode.setValue(0)
            with QSignalBlocker(self.clip_axis):
                self.clip_axis.setCurrentIndex(0)
            with QSignalBlocker(self.clip_position):
                self.clip_position.setValue(50)
                self.clip_position.setEnabled(False)
        with QSignalBlocker(self.parts):
            self.parts.clear()
            restored_item = None
            for part in model.parts:
                item = QTreeWidgetItem([str(part.id), str(part.role), str(part.section or "")])
                item.setData(0, ROLE, str(part.id))
                item.setFlags(item.flags() | Qt.ItemFlag.ItemIsUserCheckable)
                item.setCheckState(0, Qt.CheckState.Checked)
                self.parts.addTopLevelItem(item)
                if prev_selected is not None and str(part.id) == str(prev_selected):
                    restored_item = item
            if restored_item is not None:
                self.parts.setCurrentItem(restored_item)
        status = _validation_status(report)
        prefix="DSL 几何检查" if self.active_file else "构件索引预览（非 DSL 测试）"
        self.report_status.setText(f"{prefix}：{status} ｜ {len(model.parts)} 个零件（非原生工程门禁）")
        self.report_text.setPlainText(report_json)
        self.model_info.setText(f"{len(model.parts)} 个零件 · 未经工程校核" + (f" · {status}" if status not in ("通过", "待检查") else ""))
        self.model_info.setToolTip(f"Z 向上 · mm · {self.viewport.renderer_name}；离线模型不代替 CAD 真机与工程审查。")
        self.statusBar().clearMessage()

    def _change_view(self):
        self.viewport.set_view(self.view_choice.currentData())

    def _update_clip(self):
        axis = self.clip_axis.currentData()
        self.clip_position.setEnabled(bool(axis))
        self.viewport.set_clip(axis, self.clip_position.value())

    def _part_visibility_changed(self, item, column):
        if column == 0 and item.data(0, ROLE) is not None:
            self.viewport.set_hidden(item.data(0, ROLE), item.checkState(0) != Qt.CheckState.Checked)

    def _part_changed(self, item, previous):
        self.viewport.select(item.data(0, ROLE) if item else None)

    def _part_selected_in_view(self, key):
        if key:
            for i in range(self.parts.topLevelItemCount()):
                item = self.parts.topLevelItem(i)
                if item.data(0, ROLE) == key:
                    self.parts.setCurrentItem(item)
                    self.tabs.setCurrentIndex(1)
                    break
        else:
            self.parts.setCurrentItem(None)

    def _show_all(self):
        with QSignalBlocker(self.parts):
            for i in range(self.parts.topLevelItemCount()):
                self.parts.topLevelItem(i).setCheckState(0, Qt.CheckState.Checked)
        self.viewport.show_all()

    def _isolate(self):
        item = self.parts.currentItem()
        if not item:
            return
        key = item.data(0, ROLE)
        with QSignalBlocker(self.parts):
            for i in range(self.parts.topLevelItemCount()):
                p = self.parts.topLevelItem(i)
                p.setCheckState(0, Qt.CheckState.Checked if p.data(0, ROLE) == key else Qt.CheckState.Unchecked)
        self.viewport.isolate(key)

    def _save_png(self):
        if self.model is None:
            return
        image_name=self.active_file.name.removesuffix(".json").removesuffix(".dsl") if self.active_file else _safe_name(self.model.key)
        target, _ = QFileDialog.getSaveFileName(self, "保存四视图", image_name + ".png", "PNG (*.png)")
        if not target:
            return
        target = Path(target)
        if target.suffix.lower() != ".png":
            target = target.with_suffix(".png")
        QApplication.setOverrideCursor(Qt.CursorShape.WaitCursor)
        try:
            render_png(self.model, target)
            self.statusBar().showMessage(f"已保存：{target}")
        except Exception as exc:
            QMessageBox.warning(self, "导出失败", str(exc))
        finally:
            QApplication.restoreOverrideCursor()

    def _save_report(self):
        if self.model is None or self.report is None:
            return
        target, _ = QFileDialog.getSaveFileName(self, "保存检查报告", _safe_name(self.model.key) + ".json", "JSON (*.json)")
        if target:
            try:
                Path(target).write_text(_json({"key": self.model.key, "source_file":self.active_file.name if self.active_file else None,
                    "source_sha256":self._source_sha256,"edited_preview":self._source_modified,
                    "params": self.model.params, "report": self.report,
                    "scope":"离线 Manifold 几何，未验证原生工程门禁与 CAD 真机"}), encoding="utf-8")
                self.statusBar().showMessage(f"已保存：{target}")
            except Exception as exc:
                QMessageBox.warning(self, "保存失败", str(exc))

    def _export_glb(self):
        if self.model is None or not callable(getattr(engine, "export_glb", None)):
            return
        target, _ = QFileDialog.getSaveFileName(self, "导出 GLB", _safe_name(self.model.key) + ".glb", "GLB (*.glb)")
        if target:
            try:
                engine.export_glb(self.model, target)
                self.statusBar().showMessage(f"已保存：{target}")
            except Exception as exc:
                QMessageBox.warning(self, "导出失败", str(exc))

    def _batch_cases(self, choice):
        if choice == "dsl_current":
            if self.active_file is None:raise ValueError("请先打开 DSL 文件")
            return [(self.active_file,None)]
        if choice == "dsl_all":
            if not self.dsl_paths:raise ValueError("请先打开 DSL 文件或目录")
            return [(path,None) for path in self.dsl_paths]
        raise ValueError(f"未知批量 DSL 模式：{choice}")

    def _begin_batch(self):
        if self._batch_running:
            return
        try:
            cases = self._batch_cases(self.batch_choice.currentData())
        except Exception as exc:
            QMessageBox.warning(self, "批量检查", str(exc))
            return
        output = QFileDialog.getExistingDirectory(self, "选择批量检查输出目录")
        if output:
            self.start_batch(cases, output)

    def start_batch(self, cases, output):
        """Start a GUI-owned batch; each case references an on-disk DSL.
        Generating each actual model yields to the Qt event loop between cases.
        """
        if self._batch_running:
            raise RuntimeError("A batch is already running")
        self._cancel_auto_preview()
        self._batch_started = datetime.now().astimezone().isoformat()
        folder = Path(output) / datetime.now().strftime("steel_batch_%Y%m%d_%H%M%S_%f")
        folder.mkdir(parents=True, exist_ok=False)
        (folder / "images").mkdir()
        (folder / "dsl").mkdir()
        self._batch_dir = folder
        self._batch_rows = []
        self._batch_queue = list(cases)
        self._batch_total = len(self._batch_queue)
        self._batch_cancelled = False
        self._batch_running = True
        self.batch_table.setRowCount(0)
        self.batch_image.clear()
        self.cancel_batch.setEnabled(True)
        self.tree.setEnabled(False)
        self.search.setEnabled(False)
        self.dsl_tree.setEnabled(False)
        self.dsl_search.setEnabled(False)
        self.tabs.setCurrentIndex(3)
        self.batch_progress.setRange(0, max(1, self._batch_total))
        self.batch_progress.setValue(0)
        self._set_controls(self.model is not None)
        self.batch_label.setText(f"逐个读取并检查 {self._batch_total} 个 DSL 文件。取消将在当前文件完成后生效。")
        QTimer.singleShot(0, self._next_batch)

    def _cancel_batch(self):
        self._batch_cancelled = True
        self.cancel_batch.setEnabled(False)
        self.batch_label.setText("将在当前构件完成后停止。")

    def _next_batch(self):
        if not self._batch_running:
            return
        if self._batch_cancelled or not self._batch_queue:
            self._finish_batch()
            return
        info, _ = self._batch_queue.pop(0)
        source=Path(info).resolve()
        row={"key":source.stem,"name":source.name,"category":"","supported":None,"status":"待检查",
             "part_count":0,"params":None,"report":None,"image":None,
             "error":None,"built":False,"image_ok":False,
             "source_file":self._dsl_display_name(source),"source_sha256":None,"dsl_snapshot":None,"parameter_snapshot":None,"parameter_sha256":None,"parse_ok":None}
        ordinal=len(self._batch_rows)+1
        self.batch_label.setText(f"{ordinal}/{self._batch_total} 正在检查 {source.name}")
        try:
            # Preserve exact selected DSL bytes in the result package.
            # Every preview has an immutable, portable source.
            raw=source.read_bytes()
            row["source_sha256"]=hashlib.sha256(raw).hexdigest()
            filename=f"{ordinal:03d}_{source.name}"
            snapshot=Path("dsl")/filename
            (self._batch_dir/snapshot).write_bytes(raw)
            row["dsl_snapshot"]=snapshot.as_posix()
            if ap.has_sidecar(source):
                raw_recipe=ap.sidecar_path(source).read_bytes();recipe_snapshot=ap.sidecar_path(snapshot)
                (self._batch_dir/recipe_snapshot).write_bytes(raw_recipe)
                row["parameter_snapshot"]=recipe_snapshot.as_posix();row["parameter_sha256"]=hashlib.sha256(raw_recipe).hexdigest()
            key,params=dsl.load(self._batch_dir/snapshot)
            row["parse_ok"]=True
            row["key"]=str(key)
            row["params"]=dict(params)
            native=self._by_key.get(str(key),{})
            row["category"]=str(native.get("category") or "")
            model=self._build_dsl_with_progress(self._batch_dir/snapshot)
            row["supported"]=True
            row["built"]=True
            row["part_count"]=len(model.parts)
            report=getattr(model,"assembly_inspection",None) or engine.inspect_model(model,overlap_tol=.001)
            _json(report)
            row["report"]=report
            row["status"]=_validation_status(report)
            stem=source.name.removesuffix(".json").removesuffix(".dsl")
            image=Path("images")/f"{ordinal:03d}_{_safe_name(stem)}.png"
            render_png(model,self._batch_dir/image)
            row["image"]=image.as_posix()
            row["image_ok"]=True
        except InterruptedError as exc:
            self._batch_cancelled=True
            row["status"]="取消";row["error"]=str(exc)
        except NotImplementedError as exc:
            row["supported"]=False
            row["status"]="待实现"
            row["error"]=str(exc)
        except Exception as exc:
            if row["parse_ok"] is None:row["parse_ok"]=False
            row["status"]="失败"
            row["error"]=f"{type(exc).__name__}: {exc}"
        self._dsl_states[source]=row["status"]
        self._populate_dsl_tree()
        self._batch_rows.append(row)
        self._add_batch_row(row)
        self.batch_progress.setValue(len(self._batch_rows))
        try:
            self._write_batch_report()
        except Exception as exc:
            self._batch_cancelled = True
            QMessageBox.warning(self, "批量结果写入失败", str(exc))
        QTimer.singleShot(0, self._next_batch)

    def _write_batch_report(self):
        rows = self._batch_rows
        results = {
            "format": "steel-workbench-batch-v1",
            "started_at": self._batch_started, "updated_at": datetime.now().astimezone().isoformat(),
            "total": self._batch_total, "completed": len(rows),
            "cancelled": self._batch_cancelled,
            "finished": not self._batch_running,
            "build_count": sum(bool(r["built"]) for r in rows),
            "image_count": sum(bool(r["image_ok"]) for r in rows),
            "unsupported_count": sum(r["supported"] is False for r in rows),
            "error_count": sum(r["status"]=="失败" for r in rows),
            "parse_failure_count":sum(r.get("parse_ok") is False for r in rows),
            "scope":"严格 DSL 结构读取 + 离线 Manifold 几何检查及真实四视图；原生工程门禁 / CAD 真机未验证",
            "rows": rows,
        }
        tmp = self._batch_dir / "results.json.tmp"
        tmp.write_text(_json(results), encoding="utf-8")
        tmp.replace(self._batch_dir / "results.json")
        tmp_csv = self._batch_dir / "results.csv.tmp"
        with tmp_csv.open("w", encoding="utf-8-sig", newline="") as f:
            fields = ["key", "name", "category", "supported", "status", "part_count",
                      "source_file","source_sha256","dsl_snapshot","parameter_snapshot","parameter_sha256","parse_ok","built","image_ok","image","error"]
            writer = csv.DictWriter(f, fields, extrasaction="ignore")
            writer.writeheader()
            writer.writerows(rows)
        tmp_csv.replace(self._batch_dir / "results.csv")

    def _finish_batch(self):
        self._batch_running = False
        self.cancel_batch.setEnabled(False)
        self.tree.setEnabled(True)
        self.search.setEnabled(True)
        self.dsl_tree.setEnabled(True)
        self.dsl_search.setEnabled(True)
        self._set_controls(self.model is not None)
        try:
            self._write_batch_report()
            failures = sum(r["status"]=="失败" for r in self._batch_rows)
            unsupported = sum(r["supported"] is False for r in self._batch_rows)
            images = sum(bool(r["image_ok"]) for r in self._batch_rows)
            ending = "已取消" if self._batch_cancelled else "已完成"
            self.batch_label.setText(f"{ending} {len(self._batch_rows)}/{self._batch_total}，{images} 张实际四视图，{failures} 个执行错误，{unsupported} 个待实现。\n{self._batch_dir}")
        except Exception as exc:
            self.batch_label.setText(f"报告写入失败：{exc}")
        self.statusBar().showMessage(self.batch_label.text().splitlines()[0])

    def _add_batch_row(self, row):
        index = self.batch_table.rowCount()
        self.batch_table.insertRow(index)
        for col, value in enumerate((row.get("name") or row["key"], row["status"], row.get("part_count") or 0)):
            cell = QTableWidgetItem(str(value))
            cell.setToolTip(str(row["key"]) + ("\n" + str(row["error"]) if row.get("error") else ""))
            self.batch_table.setItem(index, col, cell)

    def _preview_batch_image(self, row, col, prevrow, prevcol):
        if not 0 <= row < len(self._batch_rows):
            return
        record = self._batch_rows[row]
        if record.get("image"):
            # External batch reports are user-selected but relative image paths
            # must still remain inside the report folder.
            img = (self._batch_dir / record["image"]).resolve()
            try:
                img.relative_to(self._batch_dir.resolve())
                pixmap = QPixmap(str(img))
            except (ValueError, OSError):
                pixmap = QPixmap()
            if not pixmap.isNull():
                self.batch_image.setPixmap(pixmap.scaled(max(self.batch_image.width(), 150), 220,
                    Qt.AspectRatioMode.KeepAspectRatio, Qt.TransformationMode.SmoothTransformation))
                return
        self.batch_image.clear()
        self.batch_image.setText(record.get("error") or ("该构件未生成图片：" + str(record.get("status", ""))))

    def _open_gallery(self):
        if not self._batch_rows or self._batch_dir is None:
            return
        gallery = []
        for row_num, record in enumerate(self._batch_rows):
            if not record.get("image"):
                continue
            path = (self._batch_dir / record["image"]).resolve()
            try:
                path.relative_to(self._batch_dir.resolve())
            except ValueError:
                continue
            if path.is_file():
                gallery.append((row_num, record, path))
        if not gallery:
            QMessageBox.information(self, "四视图", "该批次没有有效预览图片。")
            return
        dialog = QDialog(self)
        dialog.setWindowTitle("批量四视图浏览")
        dialog.resize(1024, 820)
        layout = QVBoxLayout(dialog)
        title = QLabel()
        layout.addWidget(title)
        picture = QLabel()
        picture.setAlignment(Qt.AlignmentFlag.AlignCenter)
        picture.setSizePolicy(QSizePolicy.Policy.Ignored, QSizePolicy.Policy.Ignored)
        layout.addWidget(picture, 1)
        buttons = QHBoxLayout()
        previous = QPushButton("上一张")
        following = QPushButton("下一张")
        buttons.addWidget(previous)
        buttons.addWidget(following)
        buttons.addStretch(1)
        close = QPushButton("关闭")
        close.clicked.connect(dialog.accept)
        buttons.addWidget(close)
        layout.addLayout(buttons)
        state = {"index": next((i for i, (n, _, _) in enumerate(gallery)
                               if n == self.batch_table.currentRow()), 0)}

        def show(offset=0):
            state["index"] = max(0, min(len(gallery)-1, state["index"] + offset))
            i = state["index"]
            num, record, path = gallery[i]
            title.setText(f"{i+1}/{len(gallery)} · {record['name']} · {record['status']}")
            pixmap = QPixmap(str(path))
            if pixmap.isNull():
                picture.setText("图片无法读取")
            else:
                picture.setPixmap(pixmap.scaled(960, 700, Qt.AspectRatioMode.KeepAspectRatio,
                                                 Qt.TransformationMode.SmoothTransformation))
            previous.setEnabled(i > 0)
            following.setEnabled(i + 1 < len(gallery))
            self.batch_table.setCurrentCell(num, 0)

        previous.clicked.connect(lambda: show(-1))
        following.clicked.connect(lambda: show(1))
        show()
        dialog.exec()

    def _load_batch_model(self, row, column):
        if not 0 <= row < len(self._batch_rows) or self._batch_running:
            return
        record = self._batch_rows[row]
        if record.get("dsl_snapshot"):
            path=(self._batch_dir/record["dsl_snapshot"]).resolve()
            if not path.is_relative_to(self._batch_dir.resolve()) or not path.is_file():
                QMessageBox.warning(self,"打开 DSL 失败","批量 DSL 副本不存在或路径无效。")
                return
            sha=record.get("source_sha256")
            if sha and hashlib.sha256(path.read_bytes()).hexdigest()!=sha:
                QMessageBox.warning(self,"打开 DSL 失败","批量 DSL 副本与检查时的文件哈希不一致。")
                return
            self.open_dsl(path,register=False)
            return
        key = record.get("key")
        if key not in self._by_key or not self._by_key[key].get("supported"):
            return
        self._show_type(key, build_now=False)
        params = record.get("params")
        if isinstance(params, dict):
            self.parameters.load(params)
        self._build_active()
        self.tabs.setCurrentIndex(0)

    def _open_results(self):
        if self._batch_running:
            return
        filename, _ = QFileDialog.getOpenFileName(self, "打开批量检查报告", "", "JSON (results.json *.json)")
        if not filename:
            return
        try:
            target = Path(filename)
            report = json.loads(target.read_text(encoding="utf-8"))
            if report.get("format") != "steel-workbench-batch-v1" or not isinstance(report.get("rows"), list):
                raise ValueError("不是工作台的批量检查报告")
            rows = report["rows"]
            if any(not isinstance(x, dict) or not isinstance(x.get("key"), str) or "status" not in x for x in rows):
                raise ValueError("批量报告条目无效")
            self._batch_dir = target.parent
            self._batch_rows = rows
            self.batch_table.setRowCount(0)
            for row in rows:
                self._add_batch_row(row)
            self.batch_label.setText(f"已加载 {len(rows)} 个历史检查结果：\n{target.parent}")
            self.batch_progress.setRange(0, max(1, int(report.get("total", len(rows)))))
            self.batch_progress.setValue(len(rows))
            self.tabs.setCurrentIndex(3)
        except Exception as exc:
            QMessageBox.warning(self, "读取批量结果失败", str(exc))

    def closeEvent(self, event):
        if self._batch_running:
            if QMessageBox.question(self, "批量检查", "批量检查仍在进行。是否取消剩余构件并关闭？") != QMessageBox.StandardButton.Yes:
                event.ignore()
                return
            self._batch_cancelled = True
            self._finish_batch()
        self._preview_timer.stop()
        self._preview_scheduler.dispose()
        # Ensure the embedded native rendering context is released.
        self.viewport.close()
        super().closeEvent(event)


def main():
    app = QApplication.instance() or QApplication(sys.argv[:1])
    app.setStyle("Fusion")
    window = WorkbenchWindow()
    window.show()
    return app.exec()


if __name__ == "__main__":
    sys.exit(main())
