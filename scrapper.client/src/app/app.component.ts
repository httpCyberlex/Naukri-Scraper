import { HttpClient } from '@angular/common/http';
import { Component, OnInit } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ScraperComponentComponent } from './scraper-component/scraper-component.component';

interface WeatherForecast {
  date: string;
  temperatureC: number;
  temperatureF: number;
  summary: string;
}

@Component({
  selector: 'app-root',
  standalone: true,
    imports: [
      RouterOutlet,
      ScraperComponentComponent
    ],
  templateUrl: './app.component.html',
  styleUrls: ['./app.component.scss']
})
export class AppComponent implements OnInit {
  // public forecasts: WeatherForecast[] = [];

  // constructor(private http: HttpClient) {}

  ngOnInit() {
   
  }

  title = 'scrapper.client';
}
