namespace Nullref.RecruiterCrm.MockData;

public static partial class MockDataSeeder
{
    internal sealed partial class ProspectBuilder
    {
        // ------------------------------------------------------------------------------------------------ enrolments

        private DateTime ComputeFirstEnrolledAt()
        {
            if (_d.EnrolledAt is { } fixedAt)
                return Sec(fixedAt);

            var firstDelay = _ctx.Sequences[_d.SequenceNumber - 1].Steps[0].Step.DelayHours;
            switch (_d.Journey)
            {
                case Journey.Queued:
                    return Sec(_now.AddMinutes(-_rng.Between(8, 40)));

                case Journey.DueNow:
                    return Sec(_now.AddHours(-firstDelay).AddMinutes(-_rng.Between(5, 50)));

                default:
                    {
                        var minAgoDays = _d.SecondEnrollment ? 35 : _d.Journey == Journey.Paused ? 3 : _d.Event != EventKind.None ? 4 : 1;
                        var maxAgoDays = _d.SecondEnrollment ? 85 : 80;

                        var wanted = _d.SourcedAt.AddDays(_rng.Between(0.2, 3.0));
                        var latest = _now.AddDays(-minAgoDays);
                        var at = wanted < latest ? wanted : latest.AddHours(-_rng.Between(0.0, 48.0));
                        var earliest = _now.AddDays(-maxAgoDays);
                        return Sec(at < earliest ? earliest : at);
                    }
            }
        }

        private void SimulateEnrollments()
        {
            var first = RunEnrollment(_ctx.Sequences[_d.SequenceNumber - 1], _firstEnrolledAt, allowEvent: !_d.SecondEnrollment, pause: _d.Journey == Journey.Paused);

            // A second, later enrolment in the re-engagement sequence: the first ran its course, a few weeks passed, the recruiter tried again.
            if (_d.SecondEnrollment
                && _d.SequenceNumber != 3
                && first.Status == EnrollmentStatusConstants.Completed
                && first.CompletedTimestamp is { } done)
            {
                var second = Sec(done.AddDays(_rng.Between(5.0, 20.0)));
                if (second < _now.AddHours(-3))
                    RunEnrollment(_ctx.Sequences[2], second, allowEvent: true, pause: false);
            }
        }

        private Enrollment RunEnrollment(SequenceInfo seq, DateTime enrolledAt, bool allowEvent, bool pause)
        {
            var number = ++_enrollmentNumber;
            var steps = seq.Steps;

            var enrollment = new Enrollment
            {
                ProspectId = _p.Id,
                SequenceId = seq.Sequence.Id,
                Status = EnrollmentStatusConstants.Active,
                CurrentStepNumber = 0,
                NextSendTimestamp = Sec(enrolledAt.AddHours(steps[0].Step.DelayHours)),
                EnrolledTimestamp = enrolledAt,
                EnrolledByUserId = _d.Owner.Id,
            }.WithId("enrollment", $"{_d.Npi}|{number}");
            _b.Enrollments.Add(enrollment);
            Created(enrollment, enrolledAt);

            var due = enrollment.NextSendTimestamp!.Value;
            var pauseAfter = pause ? _rng.Between(1, 2) : 0;
            var sentHere = 0;

            for (var i = 0; i < steps.Count; i++)
            {
                var info = steps[i];
                var step = info.Step;

                // Not due yet, or (the DueNow case) due and waiting for the dispatcher's next run.
                if (due > _now || (_d.Journey == Journey.DueNow && i == 0 && number == 1))
                {
                    enrollment.NextSendTimestamp = due;
                    return enrollment;
                }

                var tick = Sec(due.AddSeconds(_rng.Between(5, 200)));
                if (tick > _now)
                {
                    enrollment.NextSendTimestamp = due;
                    return enrollment;
                }

                var decision = Gate(step.Channel, tick);
                var windowClosed = decision.Allowed && !SendWindow.IsOpen(_d.TimeZoneId, step.SendWindowStartHour, step.SendWindowEndHour, tick);

                if (decision.Reason == ContactDecisionReasonConstants.QuietHours || windowClosed)
                {
                    // Deferred: nothing is written until the window opens, then the whole check runs again.
                    var until = SendWindow.NextOpen(_d.TimeZoneId, step.SendWindowStartHour, step.SendWindowEndHour, tick);
                    if (until <= tick)
                        until = tick.AddHours(1);

                    tick = Sec(until.AddSeconds(_rng.Between(5, 200)));
                    if (tick > _now)
                    {
                        enrollment.NextSendTimestamp = Sec(until);
                        return enrollment;
                    }

                    decision = Gate(step.Channel, tick);
                    if (decision.Reason == ContactDecisionReasonConstants.QuietHours
                        || (decision.Allowed && !SendWindow.IsOpen(_d.TimeZoneId, step.SendWindowStartHour, step.SendWindowEndHour, tick)))
                    {
                        enrollment.NextSendTimestamp = Sec(tick.AddHours(1));
                        return enrollment;
                    }
                }

                if (!decision.Allowed)
                {
                    AddBlocked(enrollment, info, decision, tick);

                    if (decision.Reason == ContactDecisionReasonConstants.DoNotContactStage)
                    {
                        End(enrollment, EnrollmentStatusConstants.StoppedByOptOut, "The prospect is marked do not contact.", tick);
                        return enrollment;
                    }

                    var afterBlock = Advance(enrollment, steps, i, tick);
                    if (afterBlock is null)
                        return enrollment;

                    due = afterBlock.Value;
                    continue;
                }

                var message = AddSent(enrollment, info, decision.Point!, tick);
                _sentCount++;
                sentHere++;
                _contactedAt ??= tick;

                var next = Advance(enrollment, steps, i, tick);

                if (allowEvent && !_eventDone && EventTriggers(message))
                    ApplyEvent(message, tick, next);

                if (enrollment.Status != EnrollmentStatusConstants.Active)
                    return enrollment;

                if (pauseAfter > 0 && sentHere >= pauseAfter)
                {
                    // Paused by the recruiter: the next send time stays as it was.
                    enrollment.Status = EnrollmentStatusConstants.Paused;
                    return enrollment;
                }

                due = next!.Value;
            }

            return enrollment;
        }

        private static DateTime? Advance(Enrollment enrollment, List<StepInfo> steps, int index, DateTime at)
        {
            enrollment.CurrentStepNumber = steps[index].Step.StepNumber;
            if (index + 1 >= steps.Count)
            {
                End(enrollment, EnrollmentStatusConstants.Completed, null, at);
                return null;
            }

            var next = Sec(at.AddHours(steps[index + 1].Step.DelayHours));
            enrollment.NextSendTimestamp = next;
            return next;
        }

        private static void End(Enrollment enrollment, EnrollmentStatusConstants status, string? reason, DateTime at)
        {
            enrollment.Status = status;
            enrollment.NextSendTimestamp = null;
            enrollment.CompletedTimestamp = at;
            enrollment.StoppedReason = Cut(reason, Enrollment.MaxLengthValues.StoppedReason);
        }

        private void StopEnrollments(EnrollmentStatusConstants status, string reason, DateTime at)
        {
            foreach (var enrollment in _b.Enrollments.Where(x => x.Status is EnrollmentStatusConstants.Active or EnrollmentStatusConstants.Paused))
                End(enrollment, status, reason, at);
        }

        // ------------------------------------------------------------------------------------------------ messages

        private Message AddSent(Enrollment enrollment, StepInfo info, PointInfo point, DateTime tick)
        {
            var step = info.Step;
            var template = info.Template;
            string? subject = null;
            string body;

            if (step.Channel == ChannelConstants.Sms)
            {
                body = MockMessageText.ComposeSms(template.Body, _values);
            }
            else
            {
                var address = _d.Brand.PostalAddress!;
                var url = UnsubscribeToken.BuildUrl(_ctx.Options.PublicBaseUrl, _ctx.Options.UnsubscribeSigningKey, point.Point.Id);
                var values = new Dictionary<string, string?>(_values, StringComparer.OrdinalIgnoreCase)
                {
                    ["unsubscribe_url"] = url,
                    ["postal_address"] = address,
                };
                (subject, body) = MockMessageText.ComposeEmail(template.Subject, template.Body, values, url, address);
            }

            var status = MessageStatusConstants.Sent;
            DateTime? delivered = null;
            string? errorCode = null;
            string? errorMessage = null;

            // The log-only sender never hears back from a carrier, so a real log-only run leaves every message Sent. The demo gives older
            // messages the outcome a provider would have reported, so that the outbox shows every status. Documented in AGENTS.md.
            if (tick < _now.AddDays(-1))
            {
                var roll = _rng.NextDouble();
                if (step.Channel == ChannelConstants.Sms)
                {
                    if (roll < 0.93)
                    {
                        status = MessageStatusConstants.Delivered;
                        delivered = Sec(tick.AddSeconds(_rng.Between(4, 70)));
                    }
                    else if (roll < 0.97)
                    {
                        status = MessageStatusConstants.Failed;
                        errorCode = "30003";
                        errorMessage = "Unreachable destination handset.";
                    }
                }
                else if (roll < 0.88)
                {
                    status = MessageStatusConstants.Delivered;
                    delivered = Sec(tick.AddSeconds(_rng.Between(10, 300)));
                }
                else if (roll < 0.90)
                {
                    status = MessageStatusConstants.Failed;
                    errorCode = "Rejected";
                    errorMessage = "The receiving server refused the message.";
                }
            }

            var message = new Message
            {
                ProspectId = _p.Id,
                ContactPointId = point.Point.Id,
                EnrollmentId = enrollment.Id,
                SequenceStepId = step.Id,
                Channel = step.Channel,
                Direction = DirectionConstants.Outbound,
                Status = status,
                FromAddress = LogOnlyFrom,
                ToAddress = point.Point.Value,
                Subject = Cut(subject, Message.MaxLengthValues.Subject),
                Body = body,
                ProviderName = LogOnlyProvider,
                ErrorCode = errorCode,
                ErrorMessage = errorMessage,
                SentTimestamp = tick,
                DeliveredTimestamp = delivered,
            }.WithId("message", $"{_d.Npi}|out|{++_messageNumber}");
            message.ProviderMessageId = $"logonly-{message.Id:N}";

            _b.Messages.Add(message);
            Created(message, tick);
            AddActivityFor(message, "Logged, not sent", tick);
            return message;
        }

        private Message AddBlocked(Enrollment enrollment, StepInfo info, Decision decision, DateTime tick)
        {
            var step = info.Step;
            var body = MergeFields.Render(info.Template.Body, _values);

            var message = new Message
            {
                ProspectId = _p.Id,
                ContactPointId = decision.Point?.Point.Id,
                EnrollmentId = enrollment.Id,
                SequenceStepId = step.Id,
                Channel = step.Channel,
                Direction = DirectionConstants.Outbound,
                Status = MessageStatusConstants.Blocked,
                FromAddress = LogOnlyFrom,
                ToAddress = decision.Point?.Point.Value ?? "(none)",
                Subject = null,
                Body = string.IsNullOrWhiteSpace(body) ? "(empty)" : body,
                ErrorCode = Cut(decision.Reason.ToString(), Message.MaxLengthValues.ErrorCode),
                ErrorMessage = Cut(decision.Message, Message.MaxLengthValues.ErrorMessage),
            }.WithId("message", $"{_d.Npi}|out|{++_messageNumber}");

            _b.Messages.Add(message);
            Created(message, tick);
            AddActivityFor(message, $"Blocked: {decision.Message}", tick);
            return message;
        }

        private Message AddInbound(Message trigger, string text, DateTime at, bool optOut)
        {
            var sms = trigger.Channel == ChannelConstants.Sms;
            var point = _points.First(x => x.Point.Id == trigger.ContactPointId).Point;
            var key = $"{_d.Npi}|in|{++_inboundNumber}";

            var message = new Message
            {
                ProspectId = _p.Id,
                ContactPointId = point.Id,
                EnrollmentId = trigger.EnrollmentId,
                Channel = trigger.Channel,
                Direction = DirectionConstants.Inbound,
                Status = MessageStatusConstants.Received,
                FromAddress = point.Value,
                ToAddress = sms ? InboundSmsTo : InboundEmailTo,
                Subject = sms ? null : Cut($"Re: {trigger.Subject}", Message.MaxLengthValues.Subject),
                Body = text,
                ProviderName = sms ? "Twilio" : "SES",
                ProviderMessageId = sms ? "SM" + MockIds.Hex("inbound", key, 32) : "ses-" + MockIds.Hex("inbound", key, 24),
                ReceivedTimestamp = at,
            }.WithId("message", key);

            _b.Messages.Add(message);
            Created(message, at);
            AddActivityFor(message, optOut ? "Opt-out received" : "Reply received", at);
            return message;
        }

        private Activity AddActivityFor(Message message, string outcome, DateTime occurred)
        {
            var activity = new Activity
            {
                ProspectId = _p.Id,
                Type = message.Channel == ChannelConstants.Sms ? ActivityTypeConstants.Text : ActivityTypeConstants.Email,
                Direction = message.Direction,
                Subject = message.Subject,
                Body = message.Body,
                Outcome = Cut(outcome, Activity.MaxLengthValues.Outcome),
                OccurredTimestamp = message.SentTimestamp ?? message.ReceivedTimestamp ?? occurred,
                LoggedByUserId = null,
                MessageId = message.Id,
            };
            _b.Activities.Add(activity);
            return activity;
        }

        private void MarkDelivered(Message message)
        {
            if (message.Status != MessageStatusConstants.Sent || message.SentTimestamp is not { } sent)
                return;

            message.Status = MessageStatusConstants.Delivered;
            message.DeliveredTimestamp = Sec(sent.AddSeconds(_rng.Between(8, 50)));
        }

        // ------------------------------------------------------------------------------------------------ events

        private bool EventTriggers(Message message)
            => _d.Event switch
            {
                EventKind.Reply => _sentCount >= _d.EventAfterSent,
                EventKind.ManualDnc => _sentCount >= _d.EventAfterSent,
                EventKind.Stop => _sentCount >= _d.EventAfterSent && message.Channel == ChannelConstants.Sms,
                EventKind.Unsub => _sentCount >= _d.EventAfterSent && message.Channel == ChannelConstants.Email,
                EventKind.Bounce => _sentCount >= _d.EventAfterSent && message.Channel == ChannelConstants.Email,
                _ => false,
            };

        /// <summary>When the prospect reacted: a delay after the message, never in the future, never after the next step was due.</summary>
        private DateTime? EventTime(DateTime sentAt, DateTime? nextDue)
        {
            var at = _d.EventAt ?? sentAt.AddHours(_d.EventDelayHours);
            var cap = _now.AddMinutes(-5);
            if (at > cap)
                at = cap;
            if (nextDue is { } limit && at > limit.AddMinutes(-10))
                at = limit.AddMinutes(-10);

            return at <= sentAt.AddMinutes(1) ? null : Sec(at);
        }

        private void ApplyEvent(Message trigger, DateTime sentAt, DateTime? nextDue)
        {
            var at = EventTime(sentAt, nextDue);
            if (at is null)
                return;

            _eventDone = true;
            switch (_d.Event)
            {
                case EventKind.Reply:
                    ApplyReply(trigger, at.Value);
                    break;
                case EventKind.Stop:
                    ApplyStop(trigger, at.Value);
                    break;
                case EventKind.Unsub:
                    ApplyUnsubscribe(trigger, at.Value);
                    break;
                case EventKind.Bounce:
                    ApplyBounce(trigger, at.Value);
                    break;
                case EventKind.ManualDnc:
                    ApplyDnc(at.Value);
                    break;
            }
        }

        private void ApplyReply(Message trigger, DateTime at)
        {
            var sms = trigger.Channel == ChannelConstants.Sms;
            var pool = (_d.Sentiment, sms) switch
            {
                (Sentiment.Positive, true) => PositiveSmsReplies,
                (Sentiment.Neutral, true) => NeutralSmsReplies,
                (Sentiment.Negative, true) => NegativeSmsReplies,
                (Sentiment.Positive, false) => PositiveEmailReplies,
                (Sentiment.Neutral, false) => NeutralEmailReplies,
                _ => NegativeEmailReplies,
            };

            var inbound = AddInbound(trigger, _rng.Pick(pool), at, optOut: false);
            MarkDelivered(trigger);
            StopEnrollments(EnrollmentStatusConstants.StoppedByReply, "Prospect replied", at);
            _engagedAt ??= at;

            if (_dncAt is null || _dncAt > at)
                AddReplyFollowUp(inbound, at);
        }

        private void ApplyStop(Message trigger, DateTime at)
        {
            const string detail = "Replied with an opt-out keyword by text message.";
            AddInbound(trigger, _rng.Pick(StopReplies), at, optOut: true);
            MarkDelivered(trigger);
            WithdrawConsent(trigger.ToAddress, ChannelConstants.Sms, at, detail);
            AddSuppression(ContactPointTypeConstants.Phone, trigger.ToAddress, SuppressionReasonConstants.OptOut, detail, at, null);
            StopEnrollments(EnrollmentStatusConstants.StoppedByOptOut, "Opted out by reply", at);
        }

        private void ApplyUnsubscribe(Message trigger, DateTime at)
        {
            const string detail = "Used the unsubscribe link in an email.";
            MarkDelivered(trigger);
            WithdrawConsent(trigger.ToAddress, ChannelConstants.Email, at, detail);
            AddSuppression(ContactPointTypeConstants.Email, trigger.ToAddress, SuppressionReasonConstants.Unsubscribed, detail, at, null);

            _b.Activities.Add(new Activity
            {
                ProspectId = _p.Id,
                Type = ActivityTypeConstants.Note,
                Direction = DirectionConstants.Unknown,
                Subject = "Unsubscribed from email",
                Body = "The prospect used the unsubscribe link in an email. Email consent was withdrawn and the address was suppressed.",
                Outcome = "Unsubscribed",
                OccurredTimestamp = at,
                LoggedByUserId = null,
            });
        }

        private void ApplyBounce(Message trigger, DateTime at)
        {
            trigger.Status = MessageStatusConstants.Failed;
            trigger.DeliveredTimestamp = null;
            trigger.ErrorCode = "Bounce";
            trigger.ErrorMessage = "The address bounced permanently.";

            AddSuppression(ContactPointTypeConstants.Email, trigger.ToAddress, SuppressionReasonConstants.Bounced, "The address bounced permanently.", at, null);

            foreach (var info in _points.Where(x => x.Point.Type == ContactPointTypeConstants.Email && x.Point.Value == trigger.ToAddress))
            {
                info.Point.IsActive = false;
                info.Point.IsPrimary = false;
                info.DeactivatedAt = at;
            }
        }

        private void ApplyDnc(DateTime at)
        {
            _dncAt = at;
            foreach (var info in _points)
            {
                AddSuppression(info.Point.Type, info.Point.Value, SuppressionReasonConstants.Manual, "Prospect marked do not contact.", at, _d.Owner.Id);
            }
        }

        // ------------------------------------------------------------------------------------------------ calls and notes

        private void AddCalls()
        {
            if (_d.Calls <= 0)
                return;

            var times = Enumerable.Range(0, _d.Calls).Select(_ => _rng.NextDouble()).OrderBy(x => x).ToList();
            for (var i = 0; i < times.Count; i++)
            {
                var spoke = _d.CallsSpoke && i == times.Count - 1;
                AddCall(RandomMoment(0.05 + 0.85 * times[i], 0.10 + 0.85 * times[i]), spoke);
            }
        }

        private void AddCall(DateTime at, bool spoke)
        {
            string outcome;
            int? duration;
            string? body = null;

            if (spoke)
            {
                outcome = "Spoke";
                duration = _rng.Between(90, 900);
                body = _rng.Pick(CallSpokeBodies);
                _engagedAt = _engagedAt is { } e && e < at ? e : at;
            }
            else
            {
                var pick = _rng.Pick(CallNoContactOutcomes);
                outcome = pick.Outcome;
                duration = pick.Seconds > 0 ? pick.Seconds : null;
                if (outcome == "Left voicemail")
                    body = $"Left a voicemail about {_d.Specialty} roles near {_d.City}.";
            }

            _contactedAt = _contactedAt is { } c && c < at ? c : at;

            _b.Activities.Add(new Activity
            {
                ProspectId = _p.Id,
                Type = ActivityTypeConstants.Call,
                Direction = DirectionConstants.Outbound,
                Subject = "Outbound call",
                Body = body,
                Outcome = outcome,
                DurationSeconds = duration,
                OccurredTimestamp = at,
                LoggedByUserId = _d.Owner.Id,
            });
        }

        private void AddNotes()
        {
            if (!_rng.Chance(0.15))
                return;

            _b.Activities.Add(new Activity
            {
                ProspectId = _p.Id,
                Type = ActivityTypeConstants.Note,
                Direction = DirectionConstants.Unknown,
                Subject = "Note",
                Body = _rng.Pick(NoteBodies),
                Outcome = null,
                OccurredTimestamp = RandomMoment(0.1, 0.9),
                LoggedByUserId = _d.Owner.Id,
            });
        }

        /// <summary>A stage past New needs the evidence that justifies it: a message or call for Contacted, a reply or a real conversation after that.</summary>
        private void EnsureEvidence()
        {
            var needsConversation = _d.Stage is ProspectStageConstants.Engaged or ProspectStageConstants.Interested
                or ProspectStageConstants.NotInterested or ProspectStageConstants.HandedOff;

            if (needsConversation && _engagedAt is null)
                AddCall(RandomMoment(0.3, 0.85), spoke: true);
            else if (_d.Stage == ProspectStageConstants.Contacted && _contactedAt is null)
                AddCall(RandomMoment(0.2, 0.8), spoke: false);
        }

        // ------------------------------------------------------------------------------------------------ hand-off

        private void AddHandoff()
        {
            var status = _d.Handoff ?? HandoffSyncStatusConstants.Synced;
            var engaged = _engagedAt ?? _sourced.AddHours(1);

            var at = Sec(engaged.AddHours(_rng.Between(2.0, 40.0)));
            if (status == HandoffSyncStatusConstants.Queued)
                at = Sec(_now.AddMinutes(-_rng.Between(3, 25)));
            if (at > _now.AddMinutes(-3))
                at = Sec(_now.AddMinutes(-3));
            if (at <= engaged)
                at = Sec(engaged.AddMinutes(5));

            _handoffAt = at;

            var handoff = new Handoff
            {
                ProspectId = _p.Id,
                HandedOffByUserId = _d.Owner.Id,
                HandedOffTimestamp = at,
                SyncStatus = status,
            }.WithId("handoff", _d.Npi);

            switch (status)
            {
                case HandoffSyncStatusConstants.Synced:
                    handoff.SyncAttemptCount = _rng.Chance(0.8) ? 1 : 2;
                    handoff.LastSyncAttemptTimestamp = Sec(at.AddMinutes(_rng.Between(1, 6)));
                    handoff.SyncedTimestamp = handoff.LastSyncAttemptTimestamp;
                    handoff.HirehubCandidateId = $"HH-{100000 + _rng.Next(900000)}";
                    break;
                case HandoffSyncStatusConstants.Failed:
                    handoff.SyncAttemptCount = 3;
                    handoff.LastSyncAttemptTimestamp = Sec(at.AddMinutes(_rng.Between(20, 90)));
                    handoff.LastError = Cut(_d.HandoffError ?? "HireHub returned 503 Service Unavailable.", Handoff.MaxLengthValues.LastError);
                    break;
            }

            if (handoff.LastSyncAttemptTimestamp is { } last && last > _now)
            {
                handoff.LastSyncAttemptTimestamp = Sec(_now.AddMinutes(-1));
                handoff.SyncedTimestamp = handoff.SyncedTimestamp is null ? null : handoff.LastSyncAttemptTimestamp;
            }

            _b.Handoff = handoff;
            Created(handoff, at);

            // What HandoffService does besides the row: ends the running enrolments and leaves a note on the timeline.
            foreach (var enrollment in _b.Enrollments.Where(x => x.Status is EnrollmentStatusConstants.Active or EnrollmentStatusConstants.Paused))
                End(enrollment, EnrollmentStatusConstants.Completed, "Handed off to HireHub", at);

            _b.Activities.Add(new Activity
            {
                ProspectId = _p.Id,
                Type = ActivityTypeConstants.Note,
                Direction = DirectionConstants.Unknown,
                Subject = "Handed off to HireHub",
                Body = "The prospect was handed off to HireHub as a candidate. Running sequences were ended.",
                Outcome = "Handed off",
                OccurredTimestamp = at,
                LoggedByUserId = _d.Owner.Id,
            });
        }

        // ------------------------------------------------------------------------------------------------ follow-ups

        private void AddReplyFollowUp(Message inbound, DateTime at)
        {
            var name = $"{_d.FirstName} {_d.LastName}".Trim();
            var how = inbound.Channel == ChannelConstants.Sms ? "text message" : "email";
            var subject = string.IsNullOrWhiteSpace(inbound.Subject) ? string.Empty : $" Subject: {OneLine(inbound.Subject)}.";
            var excerpt = Cut(OneLine(inbound.Body), 300);

            bool open;
            if (_d.KeepReplyFollowUpOpen)
                open = true;
            else if (_d.Stage is ProspectStageConstants.HandedOff or ProspectStageConstants.NotInterested)
                open = _rng.Chance(0.05);
            else if (at > _now.AddDays(-2))
                open = _rng.Chance(0.9);
            else
                open = _rng.Chance(0.35);

            var task = new FollowUpTask
            {
                ProspectId = _p.Id,
                AssignedUserId = _d.Owner.Id,
                Title = Cut($"Reply from {name} - follow up", FollowUpTask.MaxLengthValues.Title)!,
                Notes = $"They replied by {how}.{subject} \"{excerpt}\"",
                IsDone = !open,
                DueTimestamp = at,
            };
            FinishFollowUp(task, at, "reply");
        }

        private void AddPlannedFollowUps()
        {
            var open = _d.Stage is ProspectStageConstants.Contacted or ProspectStageConstants.Engaged or ProspectStageConstants.Interested;
            if (open && _rng.Chance(0.4))
            {
                var due = Sec(_now.AddDays(_rng.Between(-12.0, 10.0)));
                var done = due < _now.AddDays(-3) && _rng.Chance(0.5);
                var title = _rng.Pick(PlannedFollowUpTitles)
                    .Replace("{first}", _d.FirstName)
                    .Replace("{brand}", _d.Brand.Name)
                    .Replace("{specialty}", _d.Specialty);

                var task = new FollowUpTask
                {
                    ProspectId = _p.Id,
                    AssignedUserId = _d.Owner.Id,
                    Title = Cut(title, FollowUpTask.MaxLengthValues.Title)!,
                    Notes = null,
                    IsDone = done,
                    DueTimestamp = due,
                };
                FinishFollowUp(task, due, "planned");
            }

            if (_d.FollowUpDueToday)
            {
                var bounds = LocalDay.BoundsUtc(_d.Owner.TimeZoneId, _now);
                var due = Sec(bounds.StartUtc.AddMinutes((bounds.EndUtc - bounds.StartUtc).TotalMinutes * _rng.Between(0.15, 0.9)));
                var task = new FollowUpTask
                {
                    ProspectId = _p.Id,
                    AssignedUserId = _d.Owner.Id,
                    Title = Cut($"Call {_d.FirstName} about {_d.Specialty} roles", FollowUpTask.MaxLengthValues.Title)!,
                    Notes = "Promised a call back today.",
                    IsDone = false,
                    DueTimestamp = due,
                };
                FinishFollowUp(task, due, "today");
            }

            if (_d.OverdueFollowUpDays > 0)
            {
                var due = Sec(_now.AddDays(-_d.OverdueFollowUpDays).AddHours(_rng.Between(-3.0, 3.0)));
                var task = new FollowUpTask
                {
                    ProspectId = _p.Id,
                    AssignedUserId = _d.Owner.Id,
                    Title = Cut($"Send {_d.FirstName} the credentialing checklist", FollowUpTask.MaxLengthValues.Title)!,
                    Notes = "Asked for it on the last call. Still not sent.",
                    IsDone = false,
                    DueTimestamp = due,
                };
                FinishFollowUp(task, due, "overdue");
            }
        }

        /// <summary>Gives the task its id, its completion time (when done) and the time it should read as created.</summary>
        private void FinishFollowUp(FollowUpTask task, DateTime due, string kind)
        {
            var key = $"{_d.Npi}|fu|{kind}|{_b.FollowUps.Count}";
            task.WithId("followup", key);

            DateTime created;
            if (kind == "reply")
            {
                created = due;
            }
            else
            {
                created = due.AddDays(-_rng.Between(1.0, 8.0));
                if (created > _now.AddMinutes(-1))
                    created = _now.AddMinutes(-1);
                if (created < _sourced.AddMinutes(10))
                    created = _sourced.AddMinutes(10);
            }

            if (task.IsDone)
            {
                var finished = due.AddHours(_rng.Between(-6.0, 40.0));
                if (finished < created)
                    finished = created.AddMinutes(30);
                if (finished > _now.AddMinutes(-1))
                    finished = _now.AddMinutes(-1);
                task.CompletedTimestamp = Sec(finished);
                task.CompletedByUserId = _d.Owner.Id;
            }

            _b.FollowUps.Add(task);
            Created(task, Sec(created));
        }

        // ------------------------------------------------------------------------------------------------ finishing

        private void FinishStage()
        {
            DateTime? changed = _d.Stage switch
            {
                ProspectStageConstants.New => null,
                ProspectStageConstants.Contacted => _contactedAt ?? _engagedAt,
                ProspectStageConstants.Engaged => _engagedAt,
                ProspectStageConstants.Interested or ProspectStageConstants.NotInterested
                    => Min(_now.AddMinutes(-1), (_engagedAt ?? _sourced).AddHours(_rng.Between(1.0, 48.0))),
                ProspectStageConstants.HandedOff => _handoffAt,
                ProspectStageConstants.DoNotContact => _dncAt,
                _ => null,
            };

            _p.StageChangedTimestamp = changed is null ? null : Sec(changed.Value);
        }

        private void Seal()
        {
            var ordered = _b.Activities.OrderBy(x => x.OccurredTimestamp).ToList();
            _b.Activities.Clear();
            for (var i = 0; i < ordered.Count; i++)
            {
                var activity = ordered[i];
                activity.OccurredTimestamp = Sec(activity.OccurredTimestamp);
                activity.WithId("activity", $"{_d.Npi}|{i}");
                Created(activity, activity.OccurredTimestamp);
                _b.Activities.Add(activity);
            }

            foreach (var (key, at) in _suppressedAt)
                _ctx.Set.SuppressedAt.TryAdd(key, at);
        }

        private static DateTime Min(DateTime a, DateTime b)
            => a < b ? a : b;
    }
}
