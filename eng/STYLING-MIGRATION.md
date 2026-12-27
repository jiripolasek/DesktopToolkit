# Updating custom styles

## Dialogs after preview.6

The next preview replaces `DialogLayout` with `Dialog`. Follow the
[Dialogs migration guide](../components/Dialogs/src/README.md#migrating-from-preview6)
for the replacement template, button styles and removed resources.
The part and style names below describe the earlier preview.6 changes.

## Updating to preview.6

Apps using default templates pick up the changes automatically. For a custom
template, update `x:Name`, visual state targets, element bindings, lookups,
and UI tests together. Replace keys in merged dictionaries, resource overrides,
style references and code. There are no aliases for the old names.

## Part names

| Old name | New name |
| --- | --- |
| `StartCalendarLabel` | `PART_StartCalendarLabel` |
| `EndCalendarLabel` | `PART_EndCalendarLabel` |
| `DialogBodyContent` | `PART_BodyContent` |
| `DialogLayoutRoot` | `PART_LayoutRoot` |
| `DialogActionsLayout` | `PART_ActionsLayout` |
| `DialogActions` | `PART_Actions` |
| `MeterRoot` | `PART_MeterRoot` |
| `KeyPresenter` | `PART_KeyPresenter` |
| `InputRow` | `PART_InputRow` |
| `InputChrome` | `PART_InputChrome` |
| `SearchFilterBox` | `PART_SearchFilterBox` |
| `SearchFilterHost` | `PART_SearchFilterHost` |
| `SearchFilterBackdrop` | `PART_SearchFilterBackdrop` |
| `SearchFilterThemedBackground` | `PART_SearchFilterThemedBackground` |
| `SearchMenuSurface` | `PART_SearchMenuSurface` |
| `SearchMenuChrome` | `PART_SearchMenuChrome` |
| `SearchMenuBackdrop` | `PART_SearchMenuBackdrop` |
| `SearchResultCount` | `PART_SearchResultCount` |
| `DragGlyph` | `PART_DragGlyph` |
| `DragLabel` | `PART_DragLabel` |
| `ByteText` | `PART_ByteText` |
| `CheckedCompactContent` | `PART_CheckedCompactContent` |
| `SuggestionActionsButton` | `PART_SuggestionActionsButton` |
| `PresetLabel` | `PART_PresetLabel` |

The preset label is a text block in the combo box header. Its localization
key stays `PresetLabel`. WinUI's own parts and automation IDs keep their names.

## Accepted part types

Existing default visual types still work. Custom templates can use a derived
type, such as a `HyperlinkButton` for a `ButtonBase` part or a `StackPanel`
for a `Panel` part.

| Control | Parts | Accepted type |
| --- | --- | --- |
| `ColumnListView` | `PART_SelectionRectangle` | `FrameworkElement` |
| `CalendarDateRangePicker` | `PART_Apply`, `PART_Cancel` | `ButtonBase` |
| `Dialog` | `PART_HeaderHelpButton`, `PART_DismissButton` | `ButtonBase` |
| `DialogLayout` | `PART_HeaderHelpButton`, `PART_DismissButton` | `ButtonBase` |
| `HexEditor` | `PART_SubmitOffsetButton`, `PART_CloseOffsetButton` | `ButtonBase` |
| `BarChart` | `PART_Legend` | `Panel` |
| `FunnelChart` | `PART_Legend` | `Panel` |
| `HeatmapChart` | `PART_Legend` | `Panel` |
| `LineChart` | `PART_Legend` | `Panel` |
| `ScatterChart` | `PART_Legend` | `Panel` |
| `SpiderChart` | `PART_Legend` | `Panel` |
| `MarkdownViewer` | `PART_FindHost`, `PART_Surface` | `Panel` |
| `NotificationHost` | `PART_PeekNear`, `PART_PeekFar` | `UIElement` |
| `NotificationHost` | `PART_PeekExpand` | `ButtonBase` |
| `NotificationHost` | `PART_StackDeck`, `PART_Footer`, `PART_ScrollSurface` | `FrameworkElement` |
| `Omnibox` | `PART_EditButton`, `PART_ScopeButton`, `PART_ClearButton` | `ButtonBase` |
| `Omnibox` | `PART_EditorAccessories` | `FrameworkElement` |
| `Omnibox` | `PART_DisplayFrame` | `UIElement` |
| `PropertyGrid` | `PART_Help` | `ButtonBase` |
| `PropertyGrid` | `PART_HelpFooter` | `UIElement` |
| `PropertyGridGroupHeader` | `PART_Button` | `ButtonBase` |
| `PropertyGridRow` | `PART_Expand`, `PART_Reset` | `ButtonBase` |

Keep `Button` for the styled dialog actions and breadcrumb buttons,
`ToggleButton` for checked state, and `DropDownButton` for the date flyout.
The windowed Omnibox editor host must be a direct child of its slot.
To move trailing content with it, use a panel for the editor host and put
the trailing presenter directly in the address row.

## Resource keys

### BreadcrumbsBar

| Old key | New key |
| --- | --- |
| `ToolkitBreadcrumbItemButtonStyle` | `BreadcrumbsBarItemButtonStyle` |
| `ToolkitBreadcrumbMenuButtonStyle` | `BreadcrumbsBarMenuButtonStyle` |

### ColumnListView

| Old key | New key |
| --- | --- |
| `IdleOverlayCheckBoxTemplate` | `ColumnListViewIdleOverlayCheckBoxTemplate` |
| `ColumnHeaderSortIconStyle` | `ColumnListViewColumnHeaderSortIconStyle` |
| `ColumnHeaderDragGhostStyle` | `ColumnListViewColumnHeaderDragGhostStyle` |
| `ColumnHeaderDragTextStyle` | `ColumnListViewColumnHeaderDragTextStyle` |
| `ColumnHeaderDropMarkerStyle` | `ColumnListViewColumnHeaderDropMarkerStyle` |
| `ColumnRowTemplate` | `ColumnListViewRowTemplate` |
| `CheckedCompactTemplate` | `ColumnListViewCheckedCompactTemplate` |

### Dialogs

| Old key | New key |
| --- | --- |
| `InformationIconStyle` | `DialogInformationIconStyle` |
| `SuccessIconStyle` | `DialogSuccessIconStyle` |
| `WarningIconStyle` | `DialogWarningIconStyle` |
| `ErrorIconStyle` | `DialogErrorIconStyle` |
| `DialogLayoutStretchedButtonsStyle` | `StretchedButtonsDialogLayoutStyle` |
| `DialogContentBackground` | `DialogContentBackgroundBrush` |
| `DialogFooterBackground` | `DialogFooterBackgroundBrush` |

### HexEditor

| Old key | New key |
| --- | --- |
| `ByteRowTemplate` | `HexEditorByteRowTemplate` |
| `SelectionFillStyle` | `HexEditorSelectionFillStyle` |
| `SelectionOutlineStyle` | `HexEditorSelectionOutlineStyle` |
| `ColumnLabelStyle` | `HexEditorColumnLabelStyle` |
| `HoverMarkStyle` | `HexEditorHoverMarkStyle` |

### KeyVisual

| Old key | New key |
| --- | --- |
| `CaptureKeycapStyle` | `CaptureKeyVisualStyle` |

### Markdown

| Old key | New key |
| --- | --- |
| `MarkdownReaderForeground` | `MarkdownReaderForegroundBrush` |
| `MarkdownReaderBackground` | `MarkdownReaderBackgroundBrush` |
| `NoteIcon` | `MarkdownAlertNoteIconTemplate` |
| `TipIcon` | `MarkdownAlertTipIconTemplate` |
| `ImportantIcon` | `MarkdownAlertImportantIconTemplate` |
| `WarningIcon` | `MarkdownAlertWarningIconTemplate` |
| `CautionIcon` | `MarkdownAlertCautionIconTemplate` |
| `DocumentGripStyle` | `MarkdownEditorGripStyle` |
| `DocumentBlockGripStyle` | `MarkdownEditorBlockGripStyle` |
| `DocumentInsertStyle` | `MarkdownEditorInsertStyle` |
| `DocumentInsertGlyph` | `MarkdownEditorInsertGlyphTemplate` |
| `DocumentCrumbBarStyle` | `MarkdownEditorCrumbBarStyle` |
| `DocumentCrumbStyle` | `MarkdownEditorCrumbStyle` |
| `DocumentCrumbActiveStyle` | `MarkdownEditorCrumbActiveStyle` |
| `GripSurfaceStyle` | `MarkdownEditorGripSurfaceStyle` |
| `DocumentEllipsisGrip` | `MarkdownEditorEllipsisGripTemplate` |
| `ImageSizeFeedback` | `MarkdownEditorImageSizeFeedbackTemplate` |
| `DocumentBlockGrip` | `MarkdownEditorBlockGripTemplate` |
| `MarkdownSelectionDragBadge` | `MarkdownSelectionDragBadgeTemplate` |

### Notifications

| Old key | New key |
| --- | --- |
| `NotificationCardFluent2Template` | `Fluent2NotificationCardTemplate` |
| `NotificationCardMinimalTemplate` | `MinimalNotificationCardTemplate` |
| `NotificationCardNativeTemplate` | `NativeNotificationCardTemplate` |
| `NotificationCardFluent2Style` | `Fluent2NotificationCardStyle` |
| `NotificationCardAccentRailStyle` | `AccentRailNotificationCardStyle` |
| `NotificationCardCompactStyle` | `CompactNotificationCardStyle` |
| `NotificationCardNativeStyle` | `NativeNotificationCardStyle` |
| `NotificationCardMinimalStyle` | `MinimalNotificationCardStyle` |
| `NotificationCardAcrylicStyle` | `AcrylicNotificationCardStyle` |
| `NotificationHostFluent2Style` | `Fluent2NotificationHostStyle` |
| `NotificationHostAccentRailStyle` | `AccentRailNotificationHostStyle` |
| `NotificationHostCompactStyle` | `CompactNotificationHostStyle` |
| `NotificationHostNativeStyle` | `NativeNotificationHostStyle` |
| `NotificationHostMinimalStyle` | `MinimalNotificationHostStyle` |
| `NotificationHostAcrylicStyle` | `AcrylicNotificationHostStyle` |

### Omnibox

| Old key | New key |
| --- | --- |
| `ToolkitOmniboxTextBoxStyle` | `OmniboxTextBoxStyle` |
| `ToolkitOmniboxEditorStyle` | `OmniboxEditorStyle` |
| `ToolkitOmniboxScopeButtonStyle` | `OmniboxScopeButtonStyle` |
| `SuggestionRowMinHeight` | `OmniboxSuggestionRowMinHeight` |
| `SuggestionIconWidth` | `OmniboxSuggestionIconWidth` |
| `SuggestionColumnSpacing` | `OmniboxSuggestionColumnSpacing` |
| `SuggestionIconMargin` | `OmniboxSuggestionIconMargin` |
| `SuggestionLayout` | `OmniboxSuggestionLayout` |
| `EmptyIconSource` | `OmniboxEmptyIconSource` |
| `SuggestionPopupBorderThickness` | `OmniboxSuggestionPopupBorderThickness` |
| `SuggestionListMargin` | `OmniboxSuggestionListMargin` |
| `SuggestionRowPadding` | `OmniboxSuggestionRowPadding` |
| `SuggestionItemStyle` | `OmniboxSuggestionItemStyle` |
| `SuggestionHeaderContainerStyle` | `OmniboxSuggestionHeaderContainerStyle` |
| `SuggestionHeaderTextStyle` | `OmniboxSuggestionHeaderTextStyle` |
| `ToolkitOmniboxSuggestionTemplate` | `OmniboxSuggestionTemplate` |
| `SuggestionResultTemplate` | `OmniboxSuggestionResultTemplate` |
| `SuggestionPreviewHeaderTemplate` | `OmniboxSuggestionPreviewHeaderTemplate` |
| `SuggestionEditorTemplate` | `OmniboxSuggestionEditorTemplate` |

### SearchableFlyouts

| Old key | New key |
| --- | --- |
| `ChoiceItemStyle` | `SearchableFlyoutChoiceItemStyle` |
| `MenuFilterBoxStyle` | `SearchableMenuFilterBoxStyle` |
| `SearchFilterItemStyle` | `SearchableMenuFilterItemStyle` |
| `SearchEmptyItemStyle` | `SearchableMenuEmptyItemStyle` |
| `EmptyIconSource` | `SearchableMenuEmptyIconSource` |

### Styles

| Old key | New key |
| --- | --- |
| `StoreNavigationViewItemIconForeground` | `StoreNavigationViewItemIconForegroundBrush` |
| `StoreNavigationViewDefaultPaneBackground` | `StoreNavigationViewDefaultPaneBackgroundBrush` |
| `StoreNavigationViewExpandedPaneBackground` | `StoreNavigationViewExpandedPaneBackgroundBrush` |
| `StoreNavigationViewItemForeground` | `StoreNavigationViewItemForegroundBrush` |
| `StoreNavigationViewItemBackground` | `StoreNavigationViewItemBackgroundBrush` |
| `StoreNavigationViewItemForegroundPointerOver` | `StoreNavigationViewItemForegroundPointerOverBrush` |
| `StoreNavigationViewItemBackgroundPointerOver` | `StoreNavigationViewItemBackgroundPointerOverBrush` |
| `StoreNavigationViewItemForegroundPressed` | `StoreNavigationViewItemForegroundPressedBrush` |
| `StoreNavigationViewItemBackgroundPressed` | `StoreNavigationViewItemBackgroundPressedBrush` |
| `StoreNavigationViewItemBackgroundSelected` | `StoreNavigationViewItemBackgroundSelectedBrush` |
| `StoreNavigationViewItemBackgroundSelectedPointerOver` | `StoreNavigationViewItemBackgroundSelectedPointerOverBrush` |
| `StoreNavigationViewItemBackgroundSelectedPressed` | `StoreNavigationViewItemBackgroundSelectedPressedBrush` |

### Markdown renderer overrides

The alert icon renames above apply to the bundled XAML templates.
Keep renderer overrides such as `TipIcon` in `RenderResources`.
The unused XAML colors `MarkdownMutedColor`, `MarkdownBorderColor`,
`MarkdownSubtleColor`, `MarkdownInlineCodeColor`, `MarkdownNoteColor`,
`MarkdownTipColor`, `MarkdownImportantColor`, `MarkdownWarningColor`,
`MarkdownCautionColor`, and `MarkdownLinkColor` were removed.
Use [renderer resources](../components/Markdown/src/README.md) to customize
canvas content, including `SelectionBackground` and `SelectionForeground`.
