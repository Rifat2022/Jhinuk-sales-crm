import { Component, inject, input, model } from '@angular/core';
import { DialogModule } from 'primeng/dialog';
import { LayoutService } from '../../../core/layout/layout.service';

/** Dialog that becomes a bottom sheet on phones. */
@Component({
  selector: 'app-crm-dialog',
  imports: [DialogModule],
  template: `
    <p-dialog [(visible)]="visible" [header]="header()" [modal]="true" [draggable]="false" [dismissableMask]="true"
              [position]="layout.isMobile() ? 'bottom' : 'center'"
              [style]="layout.isMobile() ? { width: '100vw', maxHeight: '92vh', margin: 0, borderRadius: '1.25rem 1.25rem 0 0' } : { width: width() }">
      <ng-content />
      <ng-template #footer><ng-content select="[footer]" /></ng-template>
    </p-dialog>
  `,
})
export class CrmDialog {
  protected readonly layout = inject(LayoutService);
  readonly visible = model(false);
  readonly header = input('');
  readonly width = input('34rem');
}
