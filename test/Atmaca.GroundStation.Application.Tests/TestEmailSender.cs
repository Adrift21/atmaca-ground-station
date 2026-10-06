using System.Collections.Concurrent;
using System;
using System.Collections.Generic;
using System.Net.Mail;
using System.Threading.Tasks;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;
using Volo.Abp.MultiTenancy;

namespace Atmaca.GroundStation;

/// <summary>Tests never send e-mails: the messages are kept here so that a test can read them.</summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IEmailSender), typeof(TestEmailSender))]
public class TestEmailSender : EmailSenderBase, ISingletonDependency
{
    private readonly ConcurrentQueue<MailMessage> _sent = new();

    public TestEmailSender(
        ICurrentTenant currentTenant,
        IEmailSenderConfiguration configuration,
        IBackgroundJobManager backgroundJobManager)
        : base(currentTenant, configuration, backgroundJobManager)
    {
    }

    public IReadOnlyCollection<MailMessage> Sent => _sent;

    /// <summary>Lets the next message fail like an unreachable SMTP server.</summary>
    public bool FailNext { get; set; }

    protected override Task SendEmailAsync(MailMessage mail)
    {
        if (FailNext)
        {
            FailNext = false;
            throw new SmtpException(SmtpStatusCode.ServiceNotAvailable, "Test: SMTP server not reachable.");
        }

        _sent.Enqueue(mail);
        return Task.CompletedTask;
    }
}
