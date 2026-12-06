/* eslint-disable react/jsx-no-bind, no-nested-ternary -- Column headers bind their own width callbacks. */
import classNames from 'classnames';
import React, { RefObject } from 'react';
import IconButton from 'Components/Link/IconButton';
import Scroller from 'Components/Scroller/Scroller';
import TableOptionsModalWrapper from 'Components/Table/TableOptions/TableOptionsModalWrapper';
import { icons, scrollDirections } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import { CheckInputChanged } from 'typings/inputs';
import { TableOptionsChangePayload } from 'typings/Table';
import translate from 'Utilities/String/translate';
import Column from './Column';
import ColumnWidthControls from './ColumnWidthControls';
import TableHeader from './TableHeader';
import TableHeaderCell from './TableHeaderCell';
import TableSelectAllHeaderCell from './TableSelectAllHeaderCell';
import styles from './Table.css';

interface TableProps {
  className?: string;
  horizontalScroll?: boolean;
  horizontalScrollerRef?: RefObject<HTMLDivElement>;
  selectAll?: boolean;
  allSelected?: boolean;
  allUnselected?: boolean;
  columns: Column[];
  /** Optional per-screen adjustable widths. No effect on existing tables. */
  columnWidths?: Record<string, number>;
  onColumnResize?: (name: string, width: number) => void;
  optionsComponent?: React.ElementType;
  pageSize?: number;
  canModifyColumns?: boolean;
  sortKey?: string;
  sortDirection?: SortDirection;
  children?: React.ReactNode;
  onSortPress?: (name: string, sortDirection?: SortDirection) => void;
  onTableOptionChange?: (payload: TableOptionsChangePayload) => void;
  onSelectAllChange?: (change: CheckInputChanged) => void;
}

function Table({
  className = styles.table,
  horizontalScroll = true,
  horizontalScrollerRef,
  selectAll = false,
  allSelected = false,
  allUnselected = false,
  columns,
  columnWidths,
  onColumnResize,
  optionsComponent,
  pageSize,
  canModifyColumns,
  sortKey,
  sortDirection,
  children,
  onSortPress,
  onTableOptionChange,
  onSelectAllChange,
}: TableProps) {
  const resizable = !!columnWidths && !!onColumnResize;
  const visibleColumns = columns.filter((column) => column.isVisible);
  const totalWidth = resizable
    ? visibleColumns.reduce(
        (sum, column) => sum + (columnWidths[column.name] ?? 120),
        0
      )
    : 0;

  return (
    <Scroller
      ref={horizontalScrollerRef}
      className={classNames(
        styles.tableContainer,
        horizontalScroll && styles.horizontalScroll
      )}
      scrollDirection={
        horizontalScroll ? scrollDirections.HORIZONTAL : scrollDirections.NONE
      }
      autoFocus={false}
    >
      <table
        className={className}
        style={
          resizable
            ? {
                tableLayout: 'fixed',
                width: Math.max(totalWidth, 960),
                minWidth: '100%',
                maxWidth: 'none',
              }
            : undefined
        }
      >
        {resizable ? (
          <colgroup>
            {visibleColumns.map((column) => (
              <col
                key={column.name}
                style={{ width: columnWidths[column.name] ?? 120 }}
              />
            ))}
          </colgroup>
        ) : null}
        <TableHeader>
          {selectAll && onSelectAllChange ? (
            <TableSelectAllHeaderCell
              allSelected={allSelected}
              allUnselected={allUnselected}
              onSelectAllChange={onSelectAllChange}
            />
          ) : null}

          {columns.map((column) => {
            const { name, isVisible, isSortable, ...otherColumnProps } = column;

            if (!isVisible) {
              return null;
            }

            if (
              (name === 'actions' || name === 'details') &&
              onTableOptionChange
            ) {
              return (
                <TableHeaderCell
                  key={name}
                  name={name}
                  isSortable={false}
                  {...otherColumnProps}
                >
                  <TableOptionsModalWrapper
                    columns={columns}
                    optionsComponent={optionsComponent}
                    pageSize={pageSize}
                    canModifyColumns={canModifyColumns}
                    onTableOptionChange={onTableOptionChange}
                  >
                    <IconButton
                      name={icons.ADVANCED_SETTINGS}
                      aria-label={translate('AdvancedSettings')}
                    />
                  </TableOptionsModalWrapper>
                </TableHeaderCell>
              );
            }

            return (
              <TableHeaderCell
                key={column.name}
                {...column}
                sortKey={sortKey}
                sortDirection={sortDirection}
                onSortPress={onSortPress}
              >
                {resizable ? (
                  <span
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      gap: 4,
                    }}
                  >
                    {typeof column.label === 'function'
                      ? column.label()
                      : column.label}
                    {column.name !== 'select' && column.name !== 'actions' ? (
                      <ColumnWidthControls
                        name={column.name}
                        width={columnWidths[column.name] ?? 120}
                        minWidth={55}
                        onCommit={(width) => onColumnResize(column.name, width)}
                      />
                    ) : null}
                  </span>
                ) : typeof column.label === 'function' ? (
                  column.label()
                ) : (
                  column.label
                )}
              </TableHeaderCell>
            );
          })}
        </TableHeader>
        {children}
      </table>
    </Scroller>
  );
}

export default Table;
