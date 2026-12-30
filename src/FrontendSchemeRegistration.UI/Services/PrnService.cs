using FrontendSchemeRegistration.Application.DTOs;
using FrontendSchemeRegistration.Application.Extensions;
using FrontendSchemeRegistration.Application.Options;
using FrontendSchemeRegistration.Application.Services.Interfaces;
using FrontendSchemeRegistration.UI.Services.Interfaces;
using FrontendSchemeRegistration.UI.ViewModels;
using FrontendSchemeRegistration.UI.ViewModels.Prns;
using AutoMapper;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace FrontendSchemeRegistration.UI.Services;

public class PrnService : IPrnService
{
    private readonly IWebApiGatewayClient _webApiGatewayClient;
    private readonly TimeProvider _timeProvider;
    private readonly IMapper _mapper;
    private readonly ILogger<PrnService> _logger;
    private readonly string logPrefix;

    public PrnService(
        IWebApiGatewayClient webApiGatewayClient,
        TimeProvider timeProvider,
        IMapper mapper,
        IOptions<GlobalVariables> globalVariables,
        ILogger<PrnService> logger)
    {
        _webApiGatewayClient = webApiGatewayClient;
        _timeProvider = timeProvider;
        _mapper = mapper;
        _logger = logger;
        logPrefix = globalVariables.Value.LogPrefix;
    }

    public async Task<PrnSearchResultListViewModel> GetPrnSearchResultsAsync(SearchPrnsViewModel request)
    {
        _logger.LogInformation("{Logprefix}: PrnService - GetPrnSearchResultsAsync: Get Prns search results for given search criteria {Request}", logPrefix, JsonConvert.SerializeObject(request));

        PaginatedRequest paginatedRequest = request;
        var prnSearchResults = await _webApiGatewayClient.GetSearchPrnsAsync(paginatedRequest);
        _logger.LogInformation("{Logprefix}: PrnService - GetPrnSearchResultsAsync: Get aPrns search results for given search criteria server response: {SearchResults}", logPrefix, JsonConvert.SerializeObject(prnSearchResults));

        var pagingDetail = new PagingDetail
        {
            CurrentPage = prnSearchResults.CurrentPage,
            PageSize = request.PageSize,
            TotalItems = prnSearchResults.TotalItems,
            TotalPages = prnSearchResults.PageCount
        };

        var prnSearchResultListViewModel = new PrnSearchResultListViewModel
        {
            SearchString = prnSearchResults.SearchTerm,
            ActivePageOfResults = _mapper.Map<List<PrnSearchResultViewModel>>(prnSearchResults.Items),
            PagingDetail = pagingDetail,
            TypeAhead = prnSearchResults.TypeAhead,
            SelectedFilter = request.FilterBy,
            SelectedSort = request.SortBy,
            ComplianceYear = _timeProvider.GetUtcNow().GetComplianceYear()
        };

        _logger.LogInformation("{Logprefix}: PrnService - GetPrnSearchResultsAsync: Return Prn Search Result List ViewModel - {PrnSearchResultListViewModel}", logPrefix, JsonConvert.SerializeObject(prnSearchResultListViewModel));
        return prnSearchResultListViewModel;
    }
}
