import { Component, inject, signal } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { HttpClient, provideHttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
interface Session { name: string; administrator: boolean; }
@Component({selector:'app-root',standalone:true,template:`
<header>JiraClone <small>Engineering workspace</small></header>
<main>
@if (loading()) { <p role="status">Loading workspace...</p> }
@else if (session()) {
<nav aria-label="Workspace"><strong>{{session()?.name}}</strong> · {{session()?.administrator ? 'Administrator' : 'Member'}} <button [disabled]="busy()" (click)="logout()">Sign out</button></nav>
<h1>Workspace overview</h1><section><h2>Welcome to JiraClone</h2><p>Project management features are under development.</p></section>
} @else {
<section class="login"><h1>Sign in</h1><p>Access your internal engineering workspace.</p>
<form (submit)="login($event,email.value,password.value)">
<label for="email">Email address</label><input id="email" #email type="email" autocomplete="username" required>
<label for="password">Password</label><input id="password" #password type="password" autocomplete="current-password" required>
<button type="submit" [disabled]="busy()">{{busy() ? 'Signing in...' : 'Sign in'}}</button>
</form></section>
}
@if(error()){<p role="alert">{{error()}}</p>}
</main>`})
class App {
 private http=inject(HttpClient);
 session=signal<Session|null>(null);
 loading=signal(true);
 busy=signal(false);
 error=signal('');
 constructor(){void this.restore();}
 private async restore(){
  try{this.session.set(await firstValueFrom(this.http.get<Session>('/api/auth/me')));}
  catch(e:any){this.session.set(null);if(e.status!==401)this.error.set('Unable to connect to the workspace.');}
  finally{this.loading.set(false);}
 }
 private async csrf(){return (await firstValueFrom(this.http.get<{token:string}>('/api/auth/csrf'))).token;}
 async login(event:Event,email:string,password:string){
  event.preventDefault();if(this.busy())return;this.busy.set(true);this.error.set('');
  try{const token=await this.csrf();await firstValueFrom(this.http.post('/api/auth/login',{email,password},{headers:{'X-XSRF-TOKEN':token}}));await this.restore();}
  catch(e:any){this.error.set(e.status===429?'Too many attempts. Try again later.':'Sign-in failed. Check your credentials or connection.');}
  finally{this.busy.set(false);}
 }
 async logout(){
  if(this.busy())return;this.busy.set(true);this.error.set('');
  try{const token=await this.csrf();await firstValueFrom(this.http.post('/api/auth/logout',null,{headers:{'X-XSRF-TOKEN':token}}));this.session.set(null);}
  catch{this.error.set('Sign-out failed. Please retry.');}
  finally{this.busy.set(false);}
 }
}
bootstrapApplication(App,{providers:[provideHttpClient()]});
