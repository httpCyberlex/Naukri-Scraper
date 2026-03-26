import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import * as signalR from '@microsoft/signalr';
import { Subject, Observable } from 'rxjs';
import { environment } from '../../environment';

export interface ScrapeRequest {
  keyword?: string;
  city: string;
  departmentIds: number[];
  industryIds: number[];
  workModeIds: number[];
  experience?: string;
  pages: number;
  fetchWebsite: boolean;
  fetchLinkedIn: boolean;
  fetchEmail: boolean;
  directUrl?: string;
}

export interface JobResult {
  jobTitle: string;
  company: string;
  companyNaukriUrl: string;
  companyWebsite: string;
  linkedIn: string;
  email: string;
  experience: string;
  salary: string;
  location: string;
  skills: string;
  rating: string;
  posted: string;
  jobUrl: string;
}

@Injectable({ providedIn: 'root' })
export class ScrapeService {
  private hub!: signalR.HubConnection;
  private logSubject    = new Subject<string>();
  private statusSubject = new Subject<string>();

  log$    = this.logSubject.asObservable();
  status$ = this.statusSubject.asObservable();

  constructor(private http: HttpClient) {}

  async connectSignalR(sessionId: string): Promise<void> {
    this.hub = new signalR.HubConnectionBuilder()
      .withUrl(`${environment.apiUrl}/hubs/scrape`)
      .withAutomaticReconnect()
      .build();

    this.hub.on('Log',    (msg: string) => this.logSubject.next(msg));
    this.hub.on('Status', (msg: string) => this.statusSubject.next(msg));

    await this.hub.start();
    await this.hub.invoke('JoinSession', sessionId);
  }

  async disconnectSignalR(sessionId: string): Promise<void> {
    if (this.hub) {
      await this.hub.invoke('LeaveSession', sessionId);
      await this.hub.stop();
    }
  }

  startScrape(request: ScrapeRequest): Observable<{ sessionId: string }> {
    return this.http.post<{ sessionId: string }>(
      `${environment.apiUrl}/api/scrape/start`, request
    );
  }

  stopScrape(sessionId: string): Observable<any> {
    return this.http.post(`${environment.apiUrl}/api/scrape/stop/${sessionId}`, {});
  }

  getResults(sessionId: string): Observable<any> {
    return this.http.get(`${environment.apiUrl}/api/scrape/results/${sessionId}`);
  }

  downloadExcel(sessionId: string): void {
    window.open(`${environment.apiUrl}/api/scrape/export/${sessionId}`, '_blank');
  }

  getFilters(): Observable<any> {
    return this.http.get(`${environment.apiUrl}/api/scrape/filters`);
  }
}
