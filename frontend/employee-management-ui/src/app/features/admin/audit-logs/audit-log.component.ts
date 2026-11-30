import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { AuditAction, AuditLogItem } from '../../../core/models/api.models';
import { EmptyStateComponent } from '../../../shared/ui/empty-state.component';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { toDateOnly } from '../../../shared/utils/date-only';
import { createLoader } from '../../../shared/utils/loader';
import { AdminReportsApi, AUDIT_ACTIONS, AUDIT_ENTITIES, AuditLogQuery } from '../data/admin-reports.api';

const PAGE_SIZES = [10, 25, 50, 100];

interface ActionStyle {
  label: string;
  icon: string;
  tone: 'success' | 'warning' | 'danger' | 'info' | 'neutral';
}

export const ACTION_STYLES: Record<AuditAction, ActionStyle> = {
  Created: { label: 'Created', icon: 'add_circle', tone: 'success' },
  Updated: { label: 'Updated', icon: 'edit', tone: 'info' },
  Deleted: { label: 'Deleted', icon: 'delete', tone: 'danger' },
  Activated: { label: 'Activated', icon: 'person_check', tone: 'success' },
  Deactivated: { label: 'Deactivated', icon: 'person_off', tone: 'warning' },
  RoleChanged: { label: 'Role changed', icon: 'shield_person', tone: 'info' },
  PasswordReset: { label: 'Password reset', icon: 'lock_reset', tone: 'warning' },
  SignatureChanged: { label: 'Signature changed', icon: 'draw', tone: 'info' },
  SignatureRemoved: { label: 'Signature removed', icon: 'ink_eraser', tone: 'warning' },
  AttendanceCorrected: { label: 'Attendance corrected', icon: 'edit_calendar', tone: 'warning' },
};

const ENTITY_LABELS: Record<string, string> = { Employee: 'Employee', AttendanceRecord: 'Attendance record' };

/** "NationalId" / "checkOutAtUtc" → "National ID" / "Check out at UTC" for the diff table. */
export function humanizeField(field: string): string {
  const words = field
    .replace(/([a-z\d])([A-Z])/g, '$1 $2')
    .replace(/([A-Z]+)([A-Z][a-z])/g, '$1 $2')
    .split(/[\s_]+/)
    .filter(Boolean)
    .map((word) => (/^(id|utc|ip)$/i.test(word) ? word.toUpperCase() : word.toLowerCase()));
  const text = words.join(' ');
  return text.charAt(0).toUpperCase() + text.slice(1);
}

/**
 * Audit log (spec §6/§9: sensitive actions are audited; PLAN §9.4): filterable, newest first, and each entry expands
 * into a field-level old → new diff. National IDs are already masked when the server writes the entry (S9).
 */
@Component({
  selector: 'app-audit-log',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatDatepickerModule,
    MatExpansionModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    EmptyStateComponent,
    ErrorPanelComponent,
    PageHeaderComponent,
    SkeletonComponent,
  ],
  templateUrl: './audit-log.component.html',
  styleUrl: './audit-log.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuditLogComponent {
  private readonly api = inject(AdminReportsApi);

  protected readonly pageSizes = PAGE_SIZES;
  protected readonly actions = AUDIT_ACTIONS;
  protected readonly entities = AUDIT_ENTITIES;
  protected readonly actionStyles = ACTION_STYLES;
  protected readonly entityLabels = ENTITY_LABELS;

  protected readonly range = new FormGroup({
    start: new FormControl<Date | null>(null),
    end: new FormControl<Date | null>(null),
  });
  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly query = signal<AuditLogQuery>({ page: 1, pageSize: PAGE_SIZES[0] });
  protected readonly logs = createLoader(this.query, (query) => this.api.auditLogs(query, inlineErrors()));
  protected readonly hasFilters = computed(() => {
    const query = this.query();
    return !!(query.from || query.to || query.entityName || query.action || query.search);
  });

  constructor() {
    this.range.valueChanges.pipe(takeUntilDestroyed()).subscribe(({ start, end }) => {
      const valid = (date: Date | null | undefined) => !date || !Number.isNaN(date.getTime());
      if (valid(start) && valid(end) && !!start === !!end) {
        this.update({ from: start ? toDateOnly(start) : null, to: end ? toDateOnly(end) : null });
      }
    });

    this.search.valueChanges
      .pipe(
        map((value) => value.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((search) => this.update({ search: search || null }));
  }

  protected onEntity(entityName: string | null): void {
    this.update({ entityName });
  }

  protected onAction(action: AuditAction | null): void {
    this.update({ action });
  }

  protected onPage(event: PageEvent): void {
    this.query.update((query) => ({ ...query, page: event.pageIndex + 1, pageSize: event.pageSize }));
  }

  protected clearFilters(): void {
    this.range.reset({ start: null, end: null }, { emitEvent: false });
    this.search.setValue('', { emitEvent: false });
    this.query.update((query) => ({ page: 1, pageSize: query.pageSize }));
  }

  protected field(name: string): string {
    return humanizeField(name);
  }

  protected entityLabel(entry: AuditLogItem): string {
    return this.entityLabels[entry.entityName] ?? entry.entityName;
  }

  private update(changes: Partial<AuditLogQuery>): void {
    this.query.update((query) => ({ ...query, ...changes, page: 1 }));
  }
}
