import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ScraperComponentComponent } from './scraper-component.component';

describe('ScraperComponentComponent', () => {
  let component: ScraperComponentComponent;
  let fixture: ComponentFixture<ScraperComponentComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      declarations: [ScraperComponentComponent]
    })
    .compileComponents();
    
    fixture = TestBed.createComponent(ScraperComponentComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
