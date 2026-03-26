import { Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { Subscription } from 'rxjs';
import { FormGroup, FormControl, ReactiveFormsModule } from '@angular/forms';
import { CommonModule } from '@angular/common';
import { JobResult, ScrapeRequest, ScrapeService } from '../Services/scrape.service';

@Component({
  selector: 'app-scraper-component',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule
  ],
  templateUrl: './scraper-component.component.html',
  styleUrls: ['./scraper-component.component.scss']
})
export class ScraperComponentComponent implements OnInit, OnDestroy {

  @ViewChild('logBox') logBox!: ElementRef;

  form!: FormGroup;

  cities: Record<string, string> = {};
  departments: Record<number, string> = {};
  industries: Record<number, string> = {};
  workModes: Record<number, string> = {};
  experiences: Record<string, string> = {};

  running = false;
  sessionId = '';
  logLines: string[] = [];
  statusMsg = 'Ready';
  jobs: JobResult[] = [];
  done = false;

  private subs = new Subscription();

  constructor(private svc: ScrapeService) {}

  ngOnInit(): void {

    this.form = new FormGroup({
      mode: new FormControl('filters'),
      directUrl: new FormControl(''),

      keyword: new FormControl(''),
      city: new FormControl('delhi-ncr'),

      departmentIds: new FormControl([]),
      industryIds: new FormControl([]),
      workModeIds: new FormControl([]),

      experience: new FormControl(''),
      pages: new FormControl(5),

      fetchWebsite: new FormControl(false),
      fetchLinkedIn: new FormControl(false),
      fetchEmail: new FormControl(false)
    });

    this.svc.getFilters().subscribe(f => {
      this.cities = f.cities;
      this.departments = f.departments;
      this.industries = f.industries;
      this.workModes = f.workModes;
      this.experiences = f.experience;
    });

    this.subs.add(this.svc.log$.subscribe(msg => {
      this.logLines.push(msg);
      setTimeout(() => {
        if (this.logBox)
          this.logBox.nativeElement.scrollTop = this.logBox.nativeElement.scrollHeight;
      }, 50);
    }));

    this.subs.add(this.svc.status$.subscribe(msg => this.statusMsg = msg));
  }

  ngOnDestroy(): void {
    this.subs.unsubscribe();
  }

  objectKeys(obj: any): string[] {
    return Object.keys(obj);
  }

  toggleArray(field: string, id: number) {
    const current = this.form.value[field] || [];

    if (current.includes(id)) {
      this.form.patchValue({
        [field]: current.filter((x: number) => x !== id)
      });
    } else {
      this.form.patchValue({
        [field]: [...current, id]
      });
    }
  }

  isSelected(field: string, id: number): boolean {
    return this.form.value[field]?.includes(id);
  }

  async start(): Promise<void> {
    this.logLines = [];
    this.jobs = [];
    this.done = false;
    this.running = true;
    this.statusMsg = 'Starting...';

    const f = this.form.value;

    const request: ScrapeRequest = {
      keyword: f.keyword || undefined,
      city: f.city,

      departmentIds: f.departmentIds || [],
      industryIds: f.industryIds || [],
      workModeIds: f.workModeIds || [],

      experience: f.experience || undefined,
      pages: f.pages,

      fetchWebsite: f.fetchWebsite,
      fetchLinkedIn: f.fetchLinkedIn,
      fetchEmail: f.fetchEmail,

      directUrl: f.mode === 'url' ? f.directUrl : undefined
    };

    console.log("REQUEST DTO 👉", request);

    this.svc.startScrape(request).subscribe(async res => {
      this.sessionId = res.sessionId;
      await this.svc.connectSignalR(this.sessionId);

      const poll = setInterval(() => {
        this.svc.getResults(this.sessionId).subscribe({
          next: data => {
            clearInterval(poll);
            this.jobs = data.jobs;
            this.done = true;
            this.running = false;
            this.statusMsg = `Done — ${data.totalJobs} jobs scraped`;
            this.svc.disconnectSignalR(this.sessionId);
          },
          error: () => {}
        });
      }, 3000);
    });
  }

  stop(): void {
    if (this.sessionId) {
      this.svc.stopScrape(this.sessionId).subscribe();
      this.running = false;
      this.statusMsg = 'Stopping...';
    }
  }

  downloadExcel(): void {
    if (this.sessionId) this.svc.downloadExcel(this.sessionId);
  }

  selectAllDepts() {
    this.form.patchValue({
      departmentIds: Object.keys(this.departments).map(k => +k)
    });
  }

  clearDepts() {
    this.form.patchValue({ departmentIds: [] });
  }

  selectAllInds() {
    this.form.patchValue({
      industryIds: Object.keys(this.industries).map(k => +k)
    });
  }

  clearInds() {
    this.form.patchValue({ industryIds: [] });
  }
  trackByFn(index: number, item: any) {
  return item;
}
}