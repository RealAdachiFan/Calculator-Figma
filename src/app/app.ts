import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { PageTitleService } from './shared/page-title';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  constructor(readonly pageTitle: PageTitleService) {}
}
