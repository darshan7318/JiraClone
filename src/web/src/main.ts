import { Component, inject, signal } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { HttpClient, provideHttpClient } from '@angular/common/http';
@Component({selector:'app-root',standalone:true,template:`<header>JiraClone <small>Engineering workspace</small></header><main><h1>Workspace overview</h1><p>Self-hosted agile project management</p><section><h2>Service status</h2><p role="status">{{status()}}</p><button (click)="refresh()">Refresh status</button></section></main>`})
class App {
 private http=inject(HttpClient);
 status=signal('Checking...');
 constructor(){this.refresh();}
 refresh(){this.status.set('Checking...');this.http.get<{status:string}>('/api/health').subscribe({next:r=>this.status.set(r.status),error:()=>this.status.set('API unavailable')});}
}
bootstrapApplication(App,{providers:[provideHttpClient()]});
