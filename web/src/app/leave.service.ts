import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type LeaveType = 'Annual' | 'Sick' | 'Casual';
export type LeaveStatus = 'Pending' | 'Approved' | 'Rejected' | 'Cancelled';

export interface Employee { id: number; name: string; managerId: number | null; }
export interface Balance { type: LeaveType; allowance: number; used: number; pending: number; remaining: number; }
export interface LeaveRequest {
  id: number; employeeId: number; employeeName: string; type: LeaveType; start: string; end: string;
  workingDays: number; reason: string | null; status: LeaveStatus; decidedBy: number | null; decisionNote: string | null;
}
export interface NewLeave { type: LeaveType; start: string; end: string; reason: string | null; }

/** Thin client for the LeaveFlow API. The acting employee travels in the X-Employee-Id header. */
@Injectable({ providedIn: 'root' })
export class LeaveService {
  private readonly http = inject(HttpClient);

  private as(actorId: number) {
    return { headers: new HttpHeaders({ 'X-Employee-Id': String(actorId) }) };
  }

  employees(): Observable<Employee[]> { return this.http.get<Employee[]>('/api/employees'); }

  balance(employeeId: number, year: number): Observable<Balance[]> {
    return this.http.get<Balance[]>(`/api/employees/${employeeId}/balance`, { params: { year } });
  }

  requests(): Observable<LeaveRequest[]> { return this.http.get<LeaveRequest[]>('/api/leave-requests'); }

  create(actorId: number, body: NewLeave): Observable<LeaveRequest> {
    return this.http.post<LeaveRequest>('/api/leave-requests', body, this.as(actorId));
  }

  approve(actorId: number, id: number, note: string | null) {
    return this.http.post<LeaveRequest>(`/api/leave-requests/${id}/approve`, { note }, this.as(actorId));
  }

  reject(actorId: number, id: number, note: string) {
    return this.http.post<LeaveRequest>(`/api/leave-requests/${id}/reject`, { note }, this.as(actorId));
  }

  cancel(actorId: number, id: number) {
    return this.http.post<LeaveRequest>(`/api/leave-requests/${id}/cancel`, null, this.as(actorId));
  }
}
