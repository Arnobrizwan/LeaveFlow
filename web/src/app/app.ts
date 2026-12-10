import { Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { Balance, Employee, LeaveRequest, LeaveService, LeaveType } from './leave.service';

@Component({
  selector: 'app-root',
  imports: [ReactiveFormsModule],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  private readonly api = inject(LeaveService);
  private readonly fb = inject(FormBuilder);

  protected readonly types: LeaveType[] = ['Annual', 'Sick', 'Casual'];
  protected readonly employees = signal<Employee[]>([]);
  protected readonly actorId = signal(2);
  protected readonly requests = signal<LeaveRequest[]>([]);
  protected readonly balance = signal<Balance[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly year = new Date().getFullYear();

  protected readonly actor = computed(() => this.employees().find(e => e.id === this.actorId()));
  protected readonly isManager = computed(() => this.employees().some(e => e.managerId === this.actorId()));
  protected readonly mine = computed(() => this.requests().filter(r => r.employeeId === this.actorId()));
  protected readonly toDecide = computed(() => {
    const team = new Set(this.employees().filter(e => e.managerId === this.actorId()).map(e => e.id));
    return this.requests().filter(r => r.status === 'Pending' && team.has(r.employeeId));
  });

  protected readonly form = this.fb.nonNullable.group({
    type: this.fb.nonNullable.control<LeaveType>('Annual'),
    start: ['', Validators.required],
    end: ['', Validators.required],
    reason: [''],
  });

  constructor() {
    this.api.employees().subscribe(list => { this.employees.set(list); this.reload(); });
  }

  protected switchTo(id: string) {
    this.actorId.set(Number(id));
    this.error.set(null);
    this.reload();
  }

  protected submit() {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    this.run(this.api.create(this.actorId(), { ...v, reason: v.reason || null }), () => this.form.reset({ type: 'Annual' }));
  }

  protected approve(r: LeaveRequest) { this.run(this.api.approve(this.actorId(), r.id, null)); }

  protected reject(r: LeaveRequest) {
    const note = prompt(`Reason for rejecting ${r.employeeName}'s request`);
    if (note !== null) this.run(this.api.reject(this.actorId(), r.id, note));
  }

  protected cancel(r: LeaveRequest) { this.run(this.api.cancel(this.actorId(), r.id)); }

  private run(call: Observable<unknown>, after?: () => void) {
    this.error.set(null);
    call.subscribe({
      next: () => { after?.(); this.reload(); },
      error: (e: HttpErrorResponse) => this.error.set(e.error?.title ?? 'Something went wrong.'),
    });
  }

  private reload() {
    this.api.requests().subscribe(r => this.requests.set(r));
    this.api.balance(this.actorId(), this.year).subscribe(b => this.balance.set(b));
  }
}
