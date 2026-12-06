using System.Collections.Generic;
using UnityEngine;

public class MultiAgentUtility : MonoBehaviour
{
    // Agent types
    public enum AgentTeam
    {
        Adventurer,
        Enemy
    }

    public enum AgentType
    {
        GreedyGambler,
        AdaptiveFighter,
        Cobold,
        Henchman,
        Unknown
    }

    // Messages that can be sent
    public enum AgentCallout
    {
        CombatStarted,
        NeedsAssistance,
        LootStolen,
        EnemySpotted,
        TargetDefeated,
        Retreat
    }

    // Request assistance reasons
    public enum AssistanceReason
    {
        LowHealth,
        Outnumbered,
        ProtectLoot,
        ProtectAlly,
        TargetThreatened
    }

    // Info shared between agents
    public class AgentInformation
    {
        public GameObject agent;
        public AgentTeam team;

        public Vector3 position;
        public float health;

        public GameObject currentTarget;

        public bool inCombat;
        public bool needsAssistance;
    }

    // Info about assistance requests
    public class AssistanceRequest
    {
        public int requestID;

        public GameObject requestingAgent;
        public AgentTeam requestingTeam;

        public Vector3 requestPosition;
        public AssistanceReason reason;

        public List<GameObject> acceptedAgents = new List<GameObject>();
        public List<GameObject> declinedAgents = new List<GameObject>();

        public bool isActive = true;
    }

    // Agent info
    private StatScript stats;

    private void Awake()
    {
        stats = GetComponent<StatScript>();
    }






    // DECISIONS

    // Should a request be sent
    public bool ShouldRequestAssistance()
    {
        float healthPercentage = GetHealthPercentage();

        switch (GetAgentType())
        {
            case AgentType.GreedyGambler:
                return healthPercentage <= 30f;

            case AgentType.AdaptiveFighter:
                return healthPercentage <= 20f;

            case AgentType.Cobold:
                return healthPercentage <= 40f;

            case AgentType.Henchman:
                return healthPercentage <= 30f;
        }

        return false;
    }

    // Check if the multi-agent system is available
    public bool ShouldUseMultiAgentSystem()
    {
        if (CombatManager.Instance == null || MultiAgentSystem.Instance == null)
            return false;

        return CombatManager.Instance.IsInCombat;
    }

    // Should a request be accepted
    public bool ShouldAcceptAssistance(AssistanceRequest request)
    {
        if (request == null || !request.isActive)
            return false;

        if (!ShouldUseMultiAgentSystem() || !IsAlive())
            return false;

        // Agents cannot accept their own requests or requests from opposite team
        if (request.requestingAgent == gameObject || request.requestingTeam != GetTeam())
            return false;

        float healthPercentage = GetHealthPercentage();

        switch (GetAgentType())
        {
            case AgentType.GreedyGambler:
                if (request.reason == AssistanceReason.ProtectLoot)
                    return healthPercentage > 50f;

                return healthPercentage > 60f;

            case AgentType.AdaptiveFighter:
                if (request.reason == AssistanceReason.ProtectAlly)
                    return healthPercentage > 20f;

                return healthPercentage > 40f;

            case AgentType.Cobold:
                return healthPercentage > 60f;

            case AgentType.Henchman:
                if (request.reason == AssistanceReason.ProtectAlly)
                    return healthPercentage > 30f;

                return healthPercentage > 50f;
        }

        return false;
    }











    // COMMUNICATE

    // Request assistance from team
    public void RequestAssistance(AssistanceReason reason)
    {
        if (!ShouldUseMultiAgentSystem() || !IsAlive())
            return;

        MultiAgentSystem.Instance.CreateAssistanceRequest(this, reason);
    }

    // Accept an assistance request
    public bool AcceptAssistance(AssistanceRequest request)
    {
        if (!ShouldUseMultiAgentSystem() || !ShouldAcceptAssistance(request))
            return false;

        return MultiAgentSystem.Instance.AcceptAssistance(this, request);
    }

    // Decline an assistance request
    public bool DeclineAssistance(AssistanceRequest request)
    {
        if (!ShouldUseMultiAgentSystem())
            return false;

        return MultiAgentSystem.Instance.DeclineAssistance(this, request);
    }

    // Cancel active assistance request
    public void CancelAssistanceRequest()
    {
        if (!ShouldUseMultiAgentSystem())
            return;

        MultiAgentSystem.Instance.CancelAssistanceRequest(gameObject);
    }

    // Send a callout to MultiAgentSystem
    public void SendCallout(AgentCallout callout)
    {
        if (!ShouldUseMultiAgentSystem())
            return;

        MultiAgentSystem.Instance.SendCallout(this, callout);
    }

    // Respond to a callout
    public void ReceiveCallout(MultiAgentUtility sender, AgentCallout callout, AssistanceRequest request)
    {
        if (sender == null || request == null)
            return;

        // Only respond to combat callouts
        if (callout != AgentCallout.CombatStarted)
            return;

        if (!IsAlive() || CombatManager.Instance == null)
            return;

        if (CombatManager.Instance.GetCombatants().Contains(gameObject))
            return;

        if (GetComponent<AICombatBase>() == null)
        {
            Debug.LogError(name + " cannot join combat because it has no AICombatBase!");
            return;
        }

        // Decide whether to go into combat
        if (ShouldAcceptAssistance(request))
        {
            if (AcceptAssistance(request))
            {
                Debug.Log(name + " is joining combat!");

                CombatManager.Instance.AddCombatant(gameObject);
            }
        }
        else
        {
            DeclineAssistance(request);
            Debug.Log(name + " is not joining combat");
        }
    }









    // RETRIEVE INFO

    public List<AgentInformation> GetTeamInformation()
    {
        if (!ShouldUseMultiAgentSystem())
            return new List<AgentInformation>();

        return MultiAgentSystem.Instance.GetTeamInformation(this);
    }

    // Get active assistance requests from teammates
    public List<AssistanceRequest> GetAssistanceRequests()
    {
        if (!ShouldUseMultiAgentSystem())
            return new List<AssistanceRequest>();

        return MultiAgentSystem.Instance.GetAssistanceRequests(this);
    }

    // Retrieve requests agent accepted
    public List<AssistanceRequest> GetAcceptedAssistanceRequests()
    {
        if (!ShouldUseMultiAgentSystem())
            return new List<AssistanceRequest>();

        return MultiAgentSystem.Instance.GetAcceptedAssistanceRequests(this);
    }

    // Get type of AI agent
    public AgentType GetAgentType()
    {
        if (GetComponent<GreedyGambler>() != null)
            return AgentType.GreedyGambler;

        if (GetComponent<AdaptiveFighter>() != null)
            return AgentType.AdaptiveFighter;

        if (GetComponent<CoboldScript>() != null)
            return AgentType.Cobold;

        if (GetComponent<HenchmanScript>() != null)
            return AgentType.Henchman;

        Debug.LogError(name + " does not have a recognized AI script!");
        return AgentType.Unknown;
    }

    // Report the agent's current information
    public void UpdateAgentStatus()
    {
        if (!ShouldUseMultiAgentSystem())
            return;

        MultiAgentSystem.Instance.UpdateAgentStatus(this);
    }

    // Get the agent's team
    public AgentTeam GetTeam()
    {
        if (CompareTag("Adventurer"))
            return AgentTeam.Adventurer;

        if (CompareTag("Enemy"))
            return AgentTeam.Enemy;

        Debug.LogError(name + " does not have a valid AI team tag!");
        return AgentTeam.Enemy;
    }

















    // HELPER METHODS

    // Get current health percentage
    public float GetHealthPercentage()
    {
        if (stats == null || stats.GetMaxHealth() <= 0)
            return 0f;

        return (stats.GetHealth() / stats.GetMaxHealth()) * 100f;
    }

    public bool IsAlive()
    {
        return stats != null && stats.GetHealth() > 0;
    }

    public bool HasAcceptedAssistance()
    {
        return GetAcceptedAssistanceRequests().Count > 0;
    }
}
