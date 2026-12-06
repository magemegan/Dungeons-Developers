using System.Collections.Generic;
using UnityEngine;
using static MultiAgentUtility;

public class MultiAgentSystem : MonoBehaviour
{
    public static MultiAgentSystem Instance;

    // Info about all agents
    private List<AgentInformation> agents = new List<AgentInformation>();

    // All active requests
    private List<AssistanceRequest> assistanceRequests = new List<AssistanceRequest>();

    // ID for each assistance request
    private int nextRequestID = 0;

    // Event triggered whenever an agent sends a callout
    public event System.Action<MultiAgentUtility, AgentCallout> CalloutSent;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }






    // ASSISTANCE CREATION / MANAGEMENT

    // Register agent or update existing info
    public void UpdateAgentStatus(MultiAgentUtility agent)
    {
        if (agent == null)
            return;

        GameObject agentObject = agent.gameObject;

        // Find existing info
        AgentInformation info = agents.Find(a => a.agent == agentObject);

        // Create info if it's a new agent
        if (info == null)
        {
            info = new AgentInformation();
            info.agent = agentObject;
            agents.Add(info);
        }

        StatScript stats = agentObject.GetComponent<StatScript>();

        // Update agent's shared info
        info.team = agent.GetTeam();
        info.position = agentObject.transform.position;
        info.health = stats != null ? stats.GetHealth() : 0f;
        info.inCombat = CombatManager.Instance != null && CombatManager.Instance.IsInCombat;

        // Check if agent has an active assistance request
        info.needsAssistance = assistanceRequests.Exists(r => r.requestingAgent == agentObject && r.isActive);
    }

    // Create an assistance request for an agent
    public void CreateAssistanceRequest(MultiAgentUtility requester, AssistanceReason reason)
    {
        if (requester == null)
            return;

        // Stop agent from creating duplicate active requests
        bool alreadyRequested = assistanceRequests.Exists(r => r.requestingAgent == requester.gameObject && r.isActive);

        if (alreadyRequested)
            return;

        AssistanceRequest request = new AssistanceRequest();

        request.requestID = nextRequestID++;
        request.requestingAgent = requester.gameObject;
        request.requestingTeam = requester.GetTeam();
        request.requestPosition = requester.transform.position;
        request.reason = reason;

        assistanceRequests.Add(request);

        UpdateAgentStatus(requester);

        Debug.Log(requester.name + " requested assistance because: " + reason);
    }

    // Send callout to multi-agent system
    public void SendCallout(MultiAgentUtility sender, AgentCallout callout)
    {
        if (sender == null)
            return;

        Debug.Log(sender.name + " sent callout: " + callout);

        // A combat-started callout creates an assistance request
        if (callout == AgentCallout.CombatStarted)
        {
            CreateAssistanceRequest(sender, AssistanceReason.ProtectAlly);

            // Find the request that was created
            AssistanceRequest request = assistanceRequests.Find(r => r.requestingAgent == sender.gameObject && r.isActive);

            if (request != null)
            {
                // Find all active agents
                MultiAgentUtility[] allAgents = FindObjectsByType<MultiAgentUtility>(FindObjectsSortMode.None);

                foreach (MultiAgentUtility agent in allAgents)
                {
                    if (agent == null || agent == sender)
                        continue;

                    // Only notify allies.
                    if (agent.GetTeam() != sender.GetTeam())
                        continue;

                    agent.ReceiveCallout(sender, callout, request);
                }
            }
        }

        CalloutSent?.Invoke(sender, callout);
    }

    // Cancel an active assistance request
    public void CancelAssistanceRequest(GameObject requester)
    {
        if (requester == null)
            return;

        AssistanceRequest request = assistanceRequests.Find(r => r.requestingAgent == requester && r.isActive);

        if (request == null)
            return;

        request.isActive = false;

        Debug.Log(requester.name + " cancelled assistance request #" + request.requestID);

        MultiAgentUtility utility = requester.GetComponent<MultiAgentUtility>();

        if (utility != null)
            UpdateAgentStatus(utility);
    }










    // ASSISTANCE RESPONSE

    // Record that an agent accepted an assistance request
    public bool AcceptAssistance(MultiAgentUtility acceptingAgent, AssistanceRequest request)
    {
        if (acceptingAgent == null || request == null || !request.isActive)
            return false;

        // Only teammates can accept the request
        if (acceptingAgent.GetTeam() != request.requestingTeam)
            return false;

        // The requester cannot accept its own request
        if (acceptingAgent.gameObject == request.requestingAgent)
            return false;

        // Prevent duplicate responses
        if (request.acceptedAgents.Contains(acceptingAgent.gameObject) ||
            request.declinedAgents.Contains(acceptingAgent.gameObject))
            return false;

        request.acceptedAgents.Add(acceptingAgent.gameObject);

        Debug.Log(acceptingAgent.name + " accepted assistance request #" + request.requestID);

        return true;
    }

    // Record that an agent declined an assistance request
    public bool DeclineAssistance(MultiAgentUtility decliningAgent, AssistanceRequest request)
    {
        if (decliningAgent == null || request == null || !request.isActive)
            return false;

        if (decliningAgent.GetTeam() != request.requestingTeam)
            return false;

        if (decliningAgent.gameObject == request.requestingAgent)
            return false;

        if (request.acceptedAgents.Contains(decliningAgent.gameObject) ||
            request.declinedAgents.Contains(decliningAgent.gameObject))
            return false;

        request.declinedAgents.Add(decliningAgent.gameObject);

        Debug.Log(decliningAgent.name + " declined assistance request #" + request.requestID);

        return true;
    }












    // REQUEST RETRIEVAL

    // Retrieve active assistance requests from teammates
    public List<AssistanceRequest> GetAssistanceRequests(MultiAgentUtility requestingAgent)
    {
        List<AssistanceRequest> requests = new List<AssistanceRequest>();

        if (requestingAgent == null)
            return requests;

        foreach (AssistanceRequest request in assistanceRequests)
        {
            if (request == null || !request.isActive)
                continue;

            if (request.requestingAgent == null ||
                request.requestingAgent == requestingAgent.gameObject)
                continue;

            if (request.requestingTeam != requestingAgent.GetTeam())
                continue;

            // Skip requests this agent has already responded to
            if (request.acceptedAgents.Contains(requestingAgent.gameObject) ||
                request.declinedAgents.Contains(requestingAgent.gameObject))
                continue;

            requests.Add(request);
        }

        return requests;
    }

    // Retrieve active assistance requests this agent has accepted
    public List<AssistanceRequest> GetAcceptedAssistanceRequests(MultiAgentUtility requestingAgent)
    {
        List<AssistanceRequest> requests = new List<AssistanceRequest>();

        if (requestingAgent == null)
            return requests;

        foreach (AssistanceRequest request in assistanceRequests)
        {
            if (request == null || !request.isActive)
                continue;

            if (request.acceptedAgents.Contains(requestingAgent.gameObject))
                requests.Add(request);
        }

        return requests;
    }












    // INFO

    // Retrieve information about an agent's teammates
    public List<AgentInformation> GetTeamInformation(MultiAgentUtility requestingAgent)
    {
        List<AgentInformation> teamInformation = new List<AgentInformation>();

        if (requestingAgent == null)
            return teamInformation;

        RefreshAgentInformation();

        foreach (AgentInformation info in agents)
        {
            if (info.agent == null || info.agent == requestingAgent.gameObject)
                continue;

            if (info.team == requestingAgent.GetTeam())
                teamInformation.Add(info);
        }

        return teamInformation;
    }

    // Refresh the shared information for all combatants
    private void RefreshAgentInformation()
    {
        if (CombatManager.Instance == null)
            return;

        List<GameObject> combatants = CombatManager.Instance.GetCombatants();

        foreach (GameObject combatant in combatants)
        {
            if (combatant == null)
                continue;

            MultiAgentUtility utility = combatant.GetComponent<MultiAgentUtility>();

            if (utility != null)
                UpdateAgentStatus(utility);
        }

        // Remove information belonging to destroyed GameObjects
        agents.RemoveAll(info => info.agent == null);
    }
}
