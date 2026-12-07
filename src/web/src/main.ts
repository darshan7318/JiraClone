import { Component, inject, signal } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { HttpClient, provideHttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
interface Summary { total:number; done:number; counts:{status:number;count:number}[]; activeSprint:Sprint|null; sprintCounts:{status:number;count:number}[]; }
interface Sprint { id:string; name:string; goal:string; state:number; startsAt:string|null; endsAt:string|null; }
interface Attachment { id:string; name:string; size:number; uploaderId:string; createdAt:string; }
interface IssueActivity { id:string; kind:string; actorId:string; actorName?:string; previousValue:string|null; currentValue:string|null; createdAt:string; }
interface IssueComment { id:string; body:string; authorId:string; authorName?:string; createdAt:string; }
interface Issue { id:string; number:number; title:string; description:string; type:number; status:number; priority:number; assigneeId:string|null; }
interface Project { id:string; key:string; name:string; }
interface Member { id:string; email:string; }
interface Session { id: string; name: string; administrator: boolean; }
@Component({selector:'app-root',standalone:true,styles:[`.board-columns{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px}.board-column{min-width:0;background:#64748b12;padding:12px;border:1px solid #64748b55;border-radius:8px}.board-card{padding:12px;margin:8px 0;border:1px solid #64748b66;border-radius:6px;cursor:grab;overflow-wrap:anywhere}.board-card select{max-width:100%}@media(max-width:720px){.board-columns{grid-template-columns:1fr}}`],template:`
<header>JiraClone <small>Engineering workspace</small></header>
<main>
@if (loading()) { <p role="status">Loading workspace...</p> }
@else if (session()) {
<nav aria-label="Workspace"><strong>{{session()?.name}}</strong> · {{session()?.administrator ? 'Administrator' : 'Member'}} <button [disabled]="busy()" (click)="logout()">Sign out</button></nav>
<h1>Projects</h1>
@if(session()?.administrator){
<section><h2>Create project</h2><form class="project-form" (submit)="createProject($event,key,name)">
<label for="key">Project key</label><input id="key" #key required maxlength="12" pattern="[A-Za-z][A-Za-z0-9]{1,11}">
<label for="name">Project name</label><input id="name" #name required maxlength="120">
<button [disabled]="busy()">Create project</button></form></section>
<section><h2>Project directory</h2><button [disabled]="busy()" (click)="loadProjects()">Refresh</button>
@for(project of projects();track project.id){
<article class="project-row"><strong>{{project.key}}</strong><form (submit)="renameProject($event,project.id,rename.value)"><input #rename [value]="project.name" required maxlength="120" [attr.aria-label]="'Name for '+project.key"><button [disabled]="busy()">Save</button></form></article>
} @empty {<p>No projects found.</p>}
</section>
<section><h2>Project membership</h2>
<label for="membershipProject">Project</label><select id="membershipProject" #membershipProject (change)="selectProject(membershipProject.value)" [disabled]="busy()">
<option value="">Select project</option>@for(project of projects();track project.id){<option [value]="project.id">{{project.key}} — {{project.name}}</option>}
</select>
@if(selectedProject()){
<form (submit)="assignMember($event,assignment.value)"><label for="assignment">Workspace user</label><select id="assignment" #assignment required><option value="">Select user</option>@for(member of members();track member.id){<option [value]="member.id">{{member.email}}</option>}</select><button [disabled]="busy()">Assign member</button></form>
@for(member of assignedMembers();track member.id){<article class="project-row"><span>{{member.email}}</span><button [disabled]="busy()" (click)="removeMember(member.id)">Remove</button></article>} @empty {<p>No assigned members.</p>}
}
</section>
<section><h2>Workspace users</h2><form (submit)="createMember($event,memberEmail,memberPassword)">
<label for="memberEmail">Email</label><input id="memberEmail" #memberEmail type="email" required maxlength="254">
<label for="memberPassword">Initial password</label><input id="memberPassword" #memberPassword type="password" autocomplete="new-password" required minlength="12" maxlength="128">
<button [disabled]="busy()">Create member</button></form>
@for(member of members();track member.id){<p>{{member.email}}</p>}
</section>
} @else {<section><h2>Assigned projects</h2><button [disabled]="busy()" (click)="loadProjects()">Refresh</button>
@for(project of projects();track project.id){<article class="project-row"><strong>{{project.key}}</strong><span>{{project.name}}</span></article>} @empty {<p>No assigned projects.</p>}
</section>}
<section><h2>Issue directory</h2>
<label for="issueProject">Project</label><select id="issueProject" #issueProject (change)="openIssues(issueProject.value)" [disabled]="busy()"><option value="">Select project</option>@for(project of projects();track project.id){<option [value]="project.id">{{project.key}} — {{project.name}}</option>}</select>
@if(issueProjectId()){
<section aria-label="Project progress"><h3>Project overview</h3>
@if(summary();as stats){
<div class="summary-grid"><article><small>Total issues</small><strong>{{stats.total}}</strong></article><article><small>Completed</small><strong>{{stats.done}}</strong></article><article><small>In progress</small><strong>{{countStatus(stats.counts,1)}}</strong></article><article><small>To do</small><strong>{{countStatus(stats.counts,0)}}</strong></article></div>
<label>Project completion: {{completion(stats.done,stats.total)}}% <progress [value]="stats.done" [max]="stats.total || 1"></progress></label>
@if(stats.activeSprint){<h4>{{stats.activeSprint.name}}</h4><p>{{countStatus(stats.sprintCounts,2)}} of {{totalCounts(stats.sprintCounts)}} issues completed</p><progress [value]="countStatus(stats.sprintCounts,2)" [max]="totalCounts(stats.sprintCounts)||1"></progress>} @else {<p>No active sprint.</p>}
} @else {<p>Project summary unavailable.</p>}
</section>
<section aria-label="Sprint management"><h3>Sprints</h3>
<form (submit)="createSprint($event,sprintName,sprintGoal)">
<label>Sprint name<input #sprintName required maxlength="120"></label>
<label>Goal<textarea #sprintGoal maxlength="2000"></textarea></label>
<button [disabled]="busy()">Create sprint</button></form>
@for(sprint of sprints();track sprint.id){
<article class="project-row"><strong>{{sprint.name}}</strong><span>{{sprintStates[sprint.state]}}</span><span>{{sprint.goal}}</span>
@if(sprint.state===0){<button [disabled]="busy() || hasActiveSprint()" (click)="transitionSprint(sprint.id,'Active')">Start sprint</button>}
@if(sprint.state===1){<button [disabled]="busy()" (click)="transitionSprint(sprint.id,'Closed')">Complete sprint</button>}
</article>
} @empty {<p>No sprints yet.</p>}
<h4>Plan sprint work</h4>
<label>Target sprint<select #planSprint (change)="selectPlanningSprint(planSprint.value)" [disabled]="busy()"><option value="">Select sprint</option>@for(s of sprints();track s.id){<option [value]="s.id" [selected]="planningSprint()===s.id">{{s.name}}</option>}</select></label>
@if(planningSprint()){
<h4>Sprint issues ({{plannedIssues().length}})</h4>
@for(i of plannedIssues();track i.id){<article class="project-row"><span>{{issueKey()}}-{{i.number}} · {{i.title}}</span><button [disabled]="busy() || planningClosed()" (click)="moveSprintIssue(i.id,true)">Return to backlog</button></article>} @empty {<p>No assigned issues.</p>}
<h4>Product backlog ({{backlog().length}})</h4>
@for(i of backlog();track i.id){<article class="project-row"><span>{{issueKey()}}-{{i.number}} · {{i.title}}</span><button [disabled]="busy() || planningClosed()" (click)="moveSprintIssue(i.id,false)">Add to sprint</button></article>} @empty {<p>No unplanned work.</p>}
}
</section>
<div class="issue-filters"><label>Search issues <input #query type="search" [value]="issueQuery()" (input)="issueQuery.set(query.value)" placeholder="Title, description or issue key"></label><label>Priority <select #filterPriority [value]="priorityFilter()" (change)="priorityFilter.set(filterPriority.value)"><option value="">All priorities</option>@for(priority of priorityValues;track priority;let n=$index){<option [value]="n">{{priority}}</option>}</select></label><label>Type <select #filterType [value]="typeFilter()" (change)="typeFilter.set(filterType.value)"><option value="">All types</option>@for(type of typeLabels;track type;let n=$index){<option [value]="n">{{type}}</option>}</select></label><button type="button" (click)="clearIssueFilters()">Clear filters</button><p>{{filteredIssues().length}} of {{issues().length}} issues</p></div>
<section class="kanban" aria-label="Kanban board">
<h3>Board</h3>
<div class="board-columns">
@for(status of statusValues;track status;let index=$index){
<section class="board-column" (dragover)="$event.preventDefault()" (drop)="dropIssue($event,status)">
<h4>{{statusLabels[index]}} ({{issuesForStatus(index).length}})</h4>
@for(card of issuesForStatus(index);track card.id){
<article class="board-card" [attr.draggable]="!busy()" (dragstart)="dragIssue($event,card.id)">
<small>{{issueKey()}}-{{card.number}} · {{priorityValues[card.priority]}}</small>
<p>{{card.title}}</p>
<label>Move to <select #destination (change)="changeStatus(card.id,destination.value)" [disabled]="busy()">@for(value of statusValues;track value;let j=$index){<option [value]="value" [selected]="j===card.status">{{statusLabels[j]}}</option>}</select></label>
</article>
} @empty {<p>No issues</p>}
</section>
}
</div>
</section>
<form (submit)="createIssue($event,issueTitle,issueDescription,issueType.value,issuePriority.value)">
<label for="issueTitle">Title</label><input id="issueTitle" #issueTitle required maxlength="200">
<label for="issueDescription">Description</label><textarea id="issueDescription" #issueDescription maxlength="10000"></textarea>
<label for="issueType">Type</label><select id="issueType" #issueType><option>Task</option><option>Story</option><option>Bug</option><option>Epic</option></select>
<label for="issuePriority">Priority</label><select id="issuePriority" #issuePriority><option>Medium</option><option>Low</option><option>High</option><option>Critical</option></select>
<button [disabled]="busy()">Create issue</button></form>
@for(issue of filteredIssues();track issue.id){<article class="project-row"><strong>{{issueKey()}}-{{issue.number}}</strong><span>{{issue.title}}</span><span>{{statusLabels[issue.status]}}</span><button [disabled]="busy()" (click)="editingIssue.set(issue.id)">Edit</button><button [disabled]="busy()" (click)="openDiscussion(issue.id)">Discussion</button><button [disabled]="busy()" (click)="openActivity(issue.id)">History</button><button [disabled]="busy()" (click)="openAttachments(issue.id)">Attachments</button></article>
@if(attachmentIssue()===issue.id){<section aria-label="Issue attachments"><h4>Attachments</h4><p>Up to 5 MiB per file. Latest 50 attachments.</p><form (submit)="uploadAttachment($event,attachmentFile)"><label>Choose file<input #attachmentFile type="file" required [disabled]="busy()"></label><button [disabled]="busy()">Upload</button></form>@for(file of attachments();track file.id){<article class="project-row"><span>{{file.name}} ({{file.size}} bytes)</span><a [href]="attachmentUrl(issue.id,file.id)" download>Download</a>@if(canDeleteAttachment(file)){<button [disabled]="busy()" (click)="deleteAttachment(file)">Delete</button>}</article>} @empty {<p>No attachments on this list.</p>}<button [disabled]="busy()" (click)="openAttachments(issue.id)">Refresh</button><button [disabled]="busy()" (click)="resetAttachments()">Close attachments</button></section>}
@if(activityIssue()===issue.id){<section aria-label="Issue activity"><h4>Activity history</h4>
@for(entry of activity();track entry.id){<article style="overflow-wrap:anywhere"><small>{{entry.createdAt}} · {{entry.actorName || entry.actorId}}</small><p>{{entry.kind}}</p>@if(entry.previousValue!==null || entry.currentValue!==null){<p>{{entry.previousValue ?? "—"}} → {{entry.currentValue ?? "—"}}</p>}</article>} @empty {<p>No activity on this page.</p>}
<button [disabled]="busy() || activityPage()===0" (click)="loadActivity(activityPage()-1)">Previous</button><button [disabled]="busy() || activity().length!==50" (click)="loadActivity(activityPage()+1)">Next</button><button [disabled]="busy()" (click)="loadActivity(0)">Refresh history</button><button [disabled]="busy()" (click)="resetActivity()">Close history</button></section>}

@if(discussionIssue()===issue.id){
<section aria-label="Issue discussion"><h4>Discussion</h4>
@for(comment of comments();track comment.id){<article><small>{{comment.createdAt}} · {{comment.authorName || comment.authorId}}</small><p style="white-space:pre-wrap;overflow-wrap:anywhere">{{comment.body}}</p></article>} @empty {<p>No comments on this page.</p>}
<button [disabled]="busy() || commentPage()===0" (click)="loadComments(commentPage()-1)">Previous</button>
<button [disabled]="busy() || comments().length!==50" (click)="loadComments(commentPage()+1)">Next</button>
<form (submit)="postComment($event,commentBody)"><label>Comment<textarea #commentBody required maxlength="4000"></textarea></label><button [disabled]="busy()">Post comment</button></form>
<button (click)="resetDiscussion()" [disabled]="busy()">Close discussion</button></section>
}
@if(editingIssue()===issue.id){
<form (submit)="saveIssue($event,issue,editTitle.value,editDescription.value,editPriority.value)">
<label>Title<input #editTitle [value]="issue.title" required maxlength="200"></label>
<label>Description<textarea #editDescription [value]="issue.description" maxlength="10000"></textarea></label>
<label>Priority<select #editPriority [value]="priorityValues[issue.priority]">@for(priority of priorityValues;track priority){<option [value]="priority" [selected]="priority===priorityValues[issue.priority]">{{priority}}</option>}</select></label>
<button [disabled]="busy()">Save changes</button><button type="button" (click)="editingIssue.set(null)" [disabled]="busy()">Cancel</button>
</form>
}
<label>Workflow status<select #nextStatus (change)="changeStatus(issue.id,nextStatus.value)" [disabled]="busy()">@for(status of statusValues;track status;let index=$index){<option [value]="status" [selected]="index===issue.status">{{statusLabels[index]}}</option>}</select></label>} @empty {<p>No issues yet.</p>}
}
</section>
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
 planningSprint=signal('');
 plannedIssues=signal<Issue[]>([]);
 backlog=signal<Issue[]>([]);
 planningClosed(){return this.sprints().find(s=>s.id===this.planningSprint())?.state===2;}
 private resetPlanning(){this.planningSprint.set('');this.plannedIssues.set([]);this.backlog.set([]);}
 private async refreshPlanning(){
 const id=this.issueProjectId(),sprint=this.planningSprint();if(!id||!sprint)return;
 const base='/api/projects/'+encodeURIComponent(id);
 const [backlog,planned]=await Promise.all([firstValueFrom(this.http.get<Issue[]>(base+'/backlog')),firstValueFrom(this.http.get<Issue[]>(base+'/sprints/'+encodeURIComponent(sprint)+'/issues'))]);
 if(this.issueProjectId()===id&&this.planningSprint()===sprint){this.backlog.set(backlog);this.plannedIssues.set(planned);}
 }
 async selectPlanningSprint(id:string){
 this.resetPlanning();this.planningSprint.set(id);if(!id)return;
 this.busy.set(true);this.error.set('');
 try{await this.refreshPlanning();await this.loadSummary(id);}catch{this.error.set('Unable to load sprint planning.');}finally{this.busy.set(false);}
 }
 async moveSprintIssue(issueId:string,remove:boolean){
 const id=this.issueProjectId(),sprint=this.planningSprint();if(!id||!sprint||this.busy()||this.planningClosed())return;
 this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();const url='/api/projects/'+encodeURIComponent(id)+'/sprints/'+encodeURIComponent(sprint)+'/issues/'+encodeURIComponent(issueId);const options={headers:{'X-XSRF-TOKEN':token}};await firstValueFrom(remove?this.http.delete(url,options):this.http.put(url,null,options));await this.refreshPlanning();}
 catch{this.error.set('Unable to update sprint assignment. Refresh and try again.');}finally{this.busy.set(false);}
 }
 sprints=signal<Sprint[]>([]);
 sprintStates=['Planned','Active','Closed'];
 hasActiveSprint(){return this.sprints().some(s=>s.state===1);}
 private async loadSprints(id:string){
 const list=await firstValueFrom(this.http.get<Sprint[]>('/api/projects/'+encodeURIComponent(id)+'/sprints'));
 if(this.issueProjectId()===id)this.sprints.set(list);await this.loadSummary(id);
 }
 async createSprint(event:Event,name:HTMLInputElement,goal:HTMLTextAreaElement){
 event.preventDefault();const id=this.issueProjectId();if(!id||this.busy())return;
 this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.post('/api/projects/'+encodeURIComponent(id)+'/sprints',{name:name.value,goal:goal.value},{headers:{'X-XSRF-TOKEN':token}}));name.value='';goal.value='';await this.loadSprints(id);await this.refreshPlanning();}
 catch{this.error.set('Unable to create sprint.');}finally{this.busy.set(false);}
 }
 async transitionSprint(sprintId:string,state:string){
 const id=this.issueProjectId();if(!id||this.busy())return;
 this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.patch('/api/projects/'+encodeURIComponent(id)+'/sprints/'+encodeURIComponent(sprintId)+'/state',{state},{headers:{'X-XSRF-TOKEN':token}}));await this.loadSprints(id);await this.refreshPlanning();}
 catch{this.error.set('Unable to change sprint state.');}finally{this.busy.set(false);}
 }
 summary=signal<Summary|null>(null);
 countStatus(counts:{status:number;count:number}[],status:number){return counts.find(c=>c.status===status)?.count??0;}
 totalCounts(counts:{count:number}[]){return counts.reduce((sum,c)=>sum+c.count,0);}
 completion(done:number,total:number){return total?Math.round(done*100/total):0;}
 private async loadSummary(id:string){
 try{const stats=await firstValueFrom(this.http.get<Summary>('/api/projects/'+encodeURIComponent(id)+'/summary'));if(this.issueProjectId()===id)this.summary.set(stats);}
 catch{if(this.issueProjectId()===id)this.summary.set(null);}
 }
 issueProjectId=signal('');
 issues=signal<Issue[]>([]);
 statusLabels=['To do','In progress','Done'];
 statusValues=['Todo','InProgress','Done'];
 priorityValues=['Low','Medium','High','Critical'];
 attachmentIssue=signal<string|null>(null);
 attachments=signal<Attachment[]>([]);
 resetAttachments(){this.attachmentIssue.set(null);this.attachments.set([]);}
 attachmentUrl(issue:string,file?:string){return '/api/projects/'+encodeURIComponent(this.issueProjectId())+'/issues/'+encodeURIComponent(issue)+'/attachments'+(file?'/'+encodeURIComponent(file):'');}
 private async refreshAttachments(issue:string){const project=this.issueProjectId();const rows=await firstValueFrom(this.http.get<Attachment[]>(this.attachmentUrl(issue)));if(this.issueProjectId()===project&&this.attachmentIssue()===issue)this.attachments.set(rows);}
 async openAttachments(issue:string){if(this.busy())return;this.resetAttachments();this.attachmentIssue.set(issue);this.busy.set(true);this.error.set('');try{await this.refreshAttachments(issue);}catch{this.error.set('Unable to load attachments.');}finally{this.busy.set(false);}}
 async uploadAttachment(event:Event,input:HTMLInputElement){event.preventDefault();const issue=this.attachmentIssue(),file=input.files?.[0];if(!issue||!file||this.busy())return;
 if(file.size===0||file.size>5*1024*1024||file.name.length>120||!file.name.trim()||file.name==='.'||file.name==='..'||!/^[A-Za-z0-9._ -]+$/.test(file.name)){this.error.set('Choose a nonempty file up to 5 MiB with a supported filename.');return;}
 this.busy.set(true);this.error.set('');try{const token=await this.csrf();await firstValueFrom(this.http.post(this.attachmentUrl(issue)+'?name='+encodeURIComponent(file.name),file,{headers:{'X-XSRF-TOKEN':token,'Content-Type':'application/octet-stream'}}));input.value='';try{await this.refreshAttachments(issue);}catch{this.attachments.set([]);this.error.set('Uploaded, but list refresh failed. Refresh before retrying.');}}catch(e:any){this.error.set(e.status===409?'Attachment quota exceeded.':'Unable to upload attachment.');}finally{this.busy.set(false);}}
 canDeleteAttachment(file:Attachment){const user=this.session();return !!user&&(user.administrator||user.id===file.uploaderId);}
 async deleteAttachment(file:Attachment){const issue=this.attachmentIssue();if(!issue||this.busy()||!this.canDeleteAttachment(file)||!window.confirm('Delete this attachment?'))return;this.busy.set(true);this.error.set('');try{const token=await this.csrf();await firstValueFrom(this.http.delete(this.attachmentUrl(issue,file.id),{headers:{'X-XSRF-TOKEN':token}}));this.attachments.update(rows=>rows.filter(row=>row.id!==file.id));try{await this.refreshAttachments(issue);}catch{this.error.set('Deleted, but list refresh failed.');}}catch{this.error.set('Unable to delete attachment. Only the uploader or an administrator may delete it.');}finally{this.busy.set(false);}}
 activityIssue=signal<string|null>(null);
 activity=signal<IssueActivity[]>([]);
 activityPage=signal(0);
 resetActivity(){this.activityIssue.set(null);this.activity.set([]);this.activityPage.set(0);}
 async openActivity(id:string){this.resetActivity();this.activityIssue.set(id);await this.loadActivity(0);}
 async loadActivity(page:number){
 const project=this.issueProjectId(),issue=this.activityIssue();if(!project||!issue||page<0||this.busy())return;
 this.busy.set(true);this.error.set('');
 try{const rows=await firstValueFrom(this.http.get<IssueActivity[]>('/api/projects/'+encodeURIComponent(project)+'/issues/'+encodeURIComponent(issue)+'/activity?page='+page));if(this.issueProjectId()===project&&this.activityIssue()===issue){this.activity.set(rows);this.activityPage.set(page);}}
 catch{this.activity.set([]);this.error.set('Unable to load activity history.');}finally{this.busy.set(false);}
 }
 discussionIssue=signal<string|null>(null);
 comments=signal<IssueComment[]>([]);
 commentPage=signal(0);
 resetDiscussion(){this.discussionIssue.set(null);this.comments.set([]);this.commentPage.set(0);}
 async openDiscussion(id:string){this.resetDiscussion();this.discussionIssue.set(id);await this.loadComments(0);}
 private commentUrl(project:string,issue:string){return '/api/projects/'+encodeURIComponent(project)+'/issues/'+encodeURIComponent(issue)+'/comments';}
 async loadComments(page:number){
 const project=this.issueProjectId(),issue=this.discussionIssue();if(!project||!issue||page<0)return;
 try{const rows=await firstValueFrom(this.http.get<IssueComment[]>(this.commentUrl(project,issue)+'?page='+page));if(this.issueProjectId()===project&&this.discussionIssue()===issue){this.comments.set(rows);this.commentPage.set(page);}}
 catch{this.error.set('Unable to load comments.');}
 }
 async postComment(event:Event,body:HTMLTextAreaElement){
 event.preventDefault();const project=this.issueProjectId(),issue=this.discussionIssue();if(!project||!issue||this.busy()||!body.value.trim())return;
 this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.post(this.commentUrl(project,issue),{body:body.value},{headers:{'X-XSRF-TOKEN':token}}));body.value='';await this.loadComments(0);}
 catch{this.error.set('Unable to post comment.');}finally{this.busy.set(false);}
 }
 editingIssue=signal<string|null>(null);
 issueQuery=signal('');
 priorityFilter=signal('');
 typeFilter=signal('');
 typeLabels=['Epic','Story','Task','Bug','Subtask'];
 filteredIssues(){
 const q=this.issueQuery().trim().toLowerCase(),p=this.priorityFilter(),t=this.typeFilter();
 return this.issues().filter(i=>(!p||String(i.priority)===p)&&(!t||String(i.type)===t)&&(!q||[i.title,i.description,this.issueKey()+'-'+i.number].some(v=>v.toLowerCase().includes(q))));
 }
 clearIssueFilters(){this.issueQuery.set('');this.priorityFilter.set('');this.typeFilter.set('');}
 issuesForStatus(status:number){return this.filteredIssues().filter(i=>i.status===status);}
 dragIssue(event:DragEvent,id:string){if(!this.busy()&&event.dataTransfer){event.dataTransfer.setData('text/plain',id);event.dataTransfer.effectAllowed='move';}}
 async dropIssue(event:DragEvent,status:string){event.preventDefault();const id=event.dataTransfer?.getData('text/plain');const issue=this.issues().find(i=>i.id===id);if(issue&&this.statusValues[issue.status]!==status)await this.changeStatus(issue.id,status);}
 issueKey(){return this.projects().find(p=>p.id===this.issueProjectId())?.key??'';}
 selectedProject=signal('');
 assignedMembers=signal<Member[]>([]);
 members=signal<Member[]>([]);
 projects=signal<Project[]>([]);
 session=signal<Session|null>(null);
 loading=signal(true);
 busy=signal(false);
 error=signal('');
 constructor(){void this.restore();}
 private async restore(){
  try{this.session.set(await firstValueFrom(this.http.get<Session>('/api/auth/me')));await this.loadProjects();if(this.session()?.administrator)await this.loadMembers();}
  catch(e:any){this.session.set(null);if(e.status!==401)this.error.set('Unable to connect to the workspace.');}
  finally{this.loading.set(false);}
 }
 async openIssues(id:string){
 this.issueProjectId.set(id);this.summary.set(null);this.issues.set([]);this.sprints.set([]);this.resetPlanning();this.resetDiscussion();this.resetActivity();this.resetAttachments();this.clearIssueFilters();this.editingIssue.set(null);if(!id)return;
 this.busy.set(true);this.error.set('');
 try{await Promise.all([this.loadIssues(id),this.loadSprints(id)]);}catch{this.error.set('Unable to load issues.');}finally{this.busy.set(false);}
 }
 private async loadIssues(id:string){
 const list=await firstValueFrom(this.http.get<Issue[]>('/api/projects/'+encodeURIComponent(id)+'/issues'));
 if(this.issueProjectId()===id)this.issues.set(list);await this.loadSummary(id);
 }
 async saveIssue(event:Event,issue:Issue,title:string,description:string,priority:string){
 event.preventDefault();const id=this.issueProjectId();if(!id||this.busy())return;
 this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.put('/api/projects/'+encodeURIComponent(id)+'/issues/'+encodeURIComponent(issue.id),{title,description,priority,assigneeId:issue.assigneeId},{headers:{'X-XSRF-TOKEN':token}}));this.editingIssue.set(null);await this.loadIssues(id);await this.refreshPlanning();}
 catch{this.error.set('Unable to save issue.');}finally{this.busy.set(false);}
 }
 async changeStatus(issueId:string,status:string){
 const id=this.issueProjectId();if(!id||this.busy())return;this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.patch('/api/projects/'+encodeURIComponent(id)+'/issues/'+encodeURIComponent(issueId)+'/status',{status},{headers:{'X-XSRF-TOKEN':token}}));await this.loadIssues(id);await this.refreshPlanning();}
 catch{this.error.set('Unable to change status.');await this.loadIssues(id);await this.refreshPlanning();}finally{this.busy.set(false);}
 }
 async createIssue(event:Event,title:HTMLInputElement,description:HTMLTextAreaElement,type:string,priority:string){
 event.preventDefault();const id=this.issueProjectId();if(!id||this.busy())return;
 this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.post('/api/projects/'+encodeURIComponent(id)+'/issues',{title:title.value,description:description.value,type,priority},{headers:{'X-XSRF-TOKEN':token}}));title.value='';description.value='';await this.loadIssues(id);await this.refreshPlanning();}
 catch{this.error.set('Unable to create issue.');}finally{this.busy.set(false);}
 }
 async selectProject(id:string){
 this.selectedProject.set(id);this.assignedMembers.set([]);if(!id)return;
 this.busy.set(true);this.error.set('');
 try{await this.loadAssignedMembers(id);}
 catch{this.error.set('Unable to load project membership.');}
 finally{this.busy.set(false);}
 }
 private async loadAssignedMembers(id:string){
 const list=await firstValueFrom(this.http.get<Member[]>('/api/projects/'+encodeURIComponent(id)+'/members'));
 if(this.selectedProject()===id)this.assignedMembers.set(list);
 }
 async assignMember(event:Event,userId:string){event.preventDefault();await this.changeMembership(userId,false);}
 async removeMember(userId:string){await this.changeMembership(userId,true);}
 private async changeMembership(userId:string,remove:boolean){
 const id=this.selectedProject();if(!id||!userId||this.busy())return;
 this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();const url='/api/projects/'+encodeURIComponent(id)+'/members/'+encodeURIComponent(userId);const options={headers:{'X-XSRF-TOKEN':token}};
 await firstValueFrom(remove?this.http.delete(url,options):this.http.put(url,null,options));await this.loadAssignedMembers(id);}
 catch{this.error.set('Unable to update membership.');}
 finally{this.busy.set(false);}
 }
 async loadMembers(){
 try{this.members.set(await firstValueFrom(this.http.get<Member[]>('/api/users')));}
 catch{this.error.set('Unable to load users.');}
 }
 async createMember(event:Event,email:HTMLInputElement,password:HTMLInputElement){
 event.preventDefault();if(this.busy())return;this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.post('/api/users',{email:email.value,password:password.value},{headers:{'X-XSRF-TOKEN':token}}));email.value='';await this.loadMembers();}
 catch(e:any){this.error.set(e.status===409?'Account already exists.':'Unable to create account. Check password policy.');}
 finally{password.value='';this.busy.set(false);}
 }
 async loadProjects(){
 try{this.projects.set(await firstValueFrom(this.http.get<Project[]>('/api/projects')));}
 catch{this.error.set('Unable to load projects.');}
 }
 async createProject(event:Event,key:HTMLInputElement,name:HTMLInputElement){
 event.preventDefault();if(this.busy())return;this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.post('/api/projects',{key:key.value,name:name.value},{headers:{'X-XSRF-TOKEN':token}}));key.value='';name.value='';await this.loadProjects();}
 catch(e:any){this.error.set(e.status===409?'Project key already exists.':'Unable to create project.');}
 finally{this.busy.set(false);}
 }
 async renameProject(event:Event,id:string,name:string){
 event.preventDefault();if(this.busy())return;this.busy.set(true);this.error.set('');
 try{const token=await this.csrf();await firstValueFrom(this.http.put('/api/projects/'+encodeURIComponent(id),{name},{headers:{'X-XSRF-TOKEN':token}}));await this.loadProjects();}
 catch{this.error.set('Unable to rename project.');}
 finally{this.busy.set(false);}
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
  try{const token=await this.csrf();await firstValueFrom(this.http.post('/api/auth/logout',null,{headers:{'X-XSRF-TOKEN':token}}));this.session.set(null);this.projects.set([]);this.members.set([]);this.assignedMembers.set([]);this.selectedProject.set('');this.issueProjectId.set('');this.summary.set(null);this.issues.set([]);this.sprints.set([]);this.resetPlanning();this.resetDiscussion();this.resetActivity();this.resetAttachments();this.clearIssueFilters();this.editingIssue.set(null);}
  catch{this.error.set('Sign-out failed. Please retry.');}
  finally{this.busy.set(false);}
 }
}
bootstrapApplication(App,{providers:[provideHttpClient()]});
